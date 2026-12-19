/// Medication order temmplate scenarios for
/// testing purposes
module Scenarios

open Informedica.Utils.Lib.BCL
open Informedica.Utils.Lib.BCL
open Informedica.GenCore.Lib.Ranges
open Informedica.GenForm.Lib
open Informedica.GenUnits.Lib
open Informedica.GenOrder.Lib


/// The start every order in the tests is built with, so that two orders built from the same
/// medication are equal. Building reads no clock: the start is the caller's.
let testStart = System.DateTime(2026, 1, 1, 0, 0, 0, System.DateTimeKind.Utc)


let pcmSupp =
    let au = Units.Weight.kiloGram
    let fu = Units.General.general "stuk"
    let su = Units.Mass.milliGram
    let cu = su |> ValueUnit.per fu
    let tu = Units.Time.day

    { Medication.template with
        Id = "047f9e19-4cfc-43cb-b7ee-f88f23d2eab6"
        Name = "paracetamol"
        Components =
            [
                { Medication.productComponent with
                    Name = "paracetamol"
                    Form = "zetpil"
                    Quantities = 1N |> ValueUnit.singleWithUnit fu |> Some
                    Divisible = Some 1N
                    Substances =
                        [
                            { Medication.substanceItem with
                                Name = "paracetamol"
                                Concentrations =
                                    [| 120; 240; 500; 1_000; 125; 250; 60; 30; 360; 90; 750; 180 |]
                                    |> Array.map BigRational.fromInt
                                    |> ValueUnit.withUnit cu
                                    |> Some
                                Dose =
                                    { DoseLimit.limit with
                                        DoseLimitTarget = "paracetamol" |> SubstanceLimitTarget
                                        AdjustUnit = su |> Some
                                        QuantityAdjust =
                                            MinMax.createInclIncl
                                                (10N |> ValueUnit.singleWithUnit (su |> ValueUnit.per au))
                                                (20N |> ValueUnit.singleWithUnit (su |> ValueUnit.per au))
                                    }
                                    |> Some
                            }
                        ]
                }
            ]
        Route = "RECTAAL"
        OrderType = DiscontinuousOrder
        Adjust = 14N |> ValueUnit.singleWithUnit au |> Some
        Frequencies =
            [| 3N; 4N |]
            |> ValueUnit.withUnit (Units.Count.times |> ValueUnit.per tu)
            |> Some
        DoseCount = 1N |> ValueUnit.singleWithUnit Units.Count.times |> MinMax.createExact
        Dose =
            { DoseLimit.limit with Quantity = 1N |> ValueUnit.singleWithUnit fu |> MinMax.createExact }
            |> Some
    }


let amfo =
    let au = Units.Weight.kiloGram
    let fu = Units.Volume.milliLiter
    let su = Units.Mass.milliGram
    let du = Units.Mass.milliGram |> ValueUnit.per au |> ValueUnit.per Units.Time.day
    let cu = su |> ValueUnit.per fu

    { Medication.template with
        Id = "1"
        Name = "amfotericine b liposomaal"
        Route = "INTRAVENEUS"
        Quantities = None //50N |> ValueUnit.singleWithUnit fu |> Some
        OrderType = DiscontinuousOrder
        Adjust = 14N |> ValueUnit.singleWithUnit au |> Some
        Frequencies =
            Units.Count.times
            |> ValueUnit.per Units.Time.day
            |> ValueUnit.singleWithValue 1N
            |> Some
        DoseCount = 1N |> ValueUnit.singleWithUnit Units.Count.times |> MinMax.createExact
        Components =
            [
                { Medication.productComponent with
                    Name = "amfotericine b liposomaal"
                    Form = "poeder voor oplossing voor infusie"
                    Quantities = 1N |> ValueUnit.singleWithUnit fu |> Some
                    Divisible = Some 10N
                    Substances =
                        [
                            { Medication.SubstanceItem.item with
                                Name = "saccharose"
                                Concentrations =
                                    Units.Mass.milliGram
                                    |> ValueUnit.per Units.Volume.milliLiter
                                    |> ValueUnit.singleWithValue 72N
                                    |> Some
                            }
                            { Medication.SubstanceItem.item with
                                Name = "amfotericine b liposomaal"
                                Concentrations =
                                    Units.Mass.milliGram
                                    |> ValueUnit.per Units.Volume.milliLiter
                                    |> ValueUnit.singleWithValue 4N
                                    |> Some
                                Dose =
                                    { DoseLimit.limit with
                                        DoseLimitTarget = "amfotericine b liposomaal" |> SubstanceLimitTarget
                                        AdjustUnit = au |> Some
                                        PerTimeAdjust =
                                            { MinMax.empty with
                                                Min = 3N |> ValueUnit.singleWithUnit du |> Limit.inclusive |> Some
                                                Max = 5N |> ValueUnit.singleWithUnit du |> Limit.inclusive |> Some
                                            }
                                    }
                                    |> Some
                                Dilution =
                                    { SolutionRule.DilutionLimit.create (
                                          DilutionTarget.Substance "amfotericine b liposomaal"
                                      ) with
                                        Concentration =
                                            { MinMax.empty with
                                                Min =
                                                    su
                                                    |> ValueUnit.per Units.Volume.milliLiter
                                                    |> ValueUnit.singleWithValue (2N / 10N)
                                                    |> Limit.inclusive
                                                    |> Some
                                                Max =
                                                    su
                                                    |> ValueUnit.per Units.Volume.milliLiter
                                                    |> ValueUnit.singleWithValue 2N
                                                    |> Limit.inclusive
                                                    |> Some
                                            }
                                    }
                                    |> Some
                            }
                        ]
                }
                { Medication.productComponent with
                    Name = "gluc 10%"
                    Form = "vloeistof"
                    Quantities = 1N |> ValueUnit.singleWithUnit fu |> Some
                    Divisible = Some 10N
                    Substances =
                        [
                            { Medication.SubstanceItem.item with
                                Name = "energie"
                                Concentrations =
                                    Units.Energy.kiloCalorie
                                    |> ValueUnit.per Units.Volume.milliLiter
                                    |> ValueUnit.singleWithValue (4N / 10N)
                                    |> Some
                            }
                            { Medication.SubstanceItem.item with
                                Name = "koolhydraat"
                                Concentrations =
                                    Units.Mass.gram
                                    |> ValueUnit.per Units.Volume.milliLiter
                                    |> ValueUnit.singleWithValue (1N / 10N)
                                    |> Some
                            }

                        ]
                }

            ]
    }


/// The amphotericin scenario without its diluent: a 4 mg/mL vial with a dilution limit of 0.2 to 2 mg/mL.
let amfoUndiluted = { amfo with Components = [ amfo.Components |> List.head ] }


let morfCont =
    let au = Units.Weight.kiloGram
    let fu = Units.Volume.milliLiter
    let su = Units.Mass.milliGram
    let du = Units.Mass.microGram |> ValueUnit.per au |> ValueUnit.per Units.Time.hour
    let cu = su |> ValueUnit.per fu
    let ru = fu |> ValueUnit.per Units.Time.hour

    { Medication.template with
        Id = "1"
        Name = "morfine"
        Route = "INTRAVENEUS"
        Quantities = 50N |> ValueUnit.singleWithUnit fu |> Some
        Components =
            [
                { Medication.productComponent with
                    Name = "morfine"
                    Form = "injectievloeistof"
                    Quantities = 1N |> ValueUnit.singleWithUnit fu |> Some
                    Divisible = Some 10N
                    Substances =
                        [
                            { Medication.substanceItem with
                                Name = "morfin"
                                Concentrations = [| 1N; 10N |] |> ValueUnit.withUnit cu |> Some
                                Dose =
                                    { DoseLimit.limit with
                                        DoseLimitTarget = "morfin" |> SubstanceLimitTarget
                                        AdjustUnit = au |> Some
                                        RateAdjust =
                                            { MinMax.empty with
                                                Min = 10N |> ValueUnit.singleWithUnit du |> Limit.inclusive |> Some
                                                Max = 40N |> ValueUnit.singleWithUnit du |> Limit.inclusive |> Some
                                            }
                                    }
                                    |> Some
                                Dilution =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "morfin") with
                                        Quantity = 10N |> ValueUnit.singleWithUnit su |> MinMax.createExact
                                        Concentration =
                                            { MinMax.empty with
                                                Max =
                                                    su
                                                    |> ValueUnit.per Units.Volume.milliLiter
                                                    |> ValueUnit.singleWithValue 1N
                                                    |> Limit.inclusive
                                                    |> Some
                                            }
                                    }
                                    |> Some
                            }
                        ]
                }
                { Medication.productComponent with
                    Name = "gluc 10%"
                    Form = "iv fluid"
                    Quantities = 1N |> ValueUnit.singleWithUnit fu |> Some
                    Divisible = Some 10N
                    Substances =
                        [
                            { Medication.SubstanceItem.item with
                                Name = "energie"
                                Concentrations =
                                    Units.Energy.kiloCalorie
                                    |> ValueUnit.per Units.Volume.milliLiter
                                    |> ValueUnit.singleWithValue (4N / 10N)
                                    |> Some
                            }
                            { Medication.SubstanceItem.item with
                                Name = "koolhydraat"
                                Concentrations =
                                    Units.Mass.gram
                                    |> ValueUnit.per Units.Volume.milliLiter
                                    |> ValueUnit.singleWithValue (1N / 10N)
                                    |> Some
                            }

                        ]
                }
            ]
        OrderType = ContinuousOrder
        Adjust = 14N |> ValueUnit.singleWithUnit au |> Some
        Dose =
            { DoseLimit.limit with
                DoseLimitTarget = OrderableLimitTarget
                AdjustUnit = None
            }
            |> Some
        DoseCount = 1N |> ValueUnit.singleWithUnit Units.Count.times |> MinMax.createExact
    }


let pcmDrink =
    let au = Units.Weight.kiloGram
    let fu = Units.Volume.milliLiter
    let su = Units.Mass.milliGram
    let cu = su |> ValueUnit.per fu
    let tu = Units.Time.day

    { Medication.template with
        Id = "pcm-drank"
        Name = "paracetamol drank"
        Components =
            [
                { Medication.productComponent with
                    Name = "paracetamol"
                    Form = "drank"
                    Quantities = 5N |> ValueUnit.singleWithUnit fu |> Some
                    Divisible = Some 1N
                    Substances =
                        [
                            { Medication.substanceItem with
                                Name = "paracetamol"
                                Concentrations = 24N |> ValueUnit.singleWithUnit cu |> Some
                                Dose =
                                    { DoseLimit.limit with
                                        DoseLimitTarget = "paracetamol" |> SubstanceLimitTarget
                                        AdjustUnit = su |> Some
                                        PerTimeAdjust =
                                            MinMax.createInclIncl
                                                (60N
                                                 |> ValueUnit.singleWithUnit (
                                                     su |> ValueUnit.per au |> ValueUnit.per tu
                                                 ))
                                                (90N
                                                 |> ValueUnit.singleWithUnit (
                                                     su |> ValueUnit.per au |> ValueUnit.per tu
                                                 ))
                                    }
                                    |> Some
                            }
                        ]
                }
            ]
        Route = "or"
        OrderType = DiscontinuousOrder
        Adjust = 10N |> ValueUnit.singleWithUnit au |> Some
        Frequencies =
            [| 3N; 4N; 6N |]
            |> ValueUnit.withUnit (Units.Count.times |> ValueUnit.per tu)
            |> Some
        DoseCount = 1N |> ValueUnit.singleWithUnit Units.Count.times |> MinMax.createExact
    }


let cotrim =
    let au = Units.Weight.kiloGram
    let fu = Units.Volume.milliLiter
    let su = Units.Mass.milliGram
    let cu = su |> ValueUnit.per fu
    let tu = Units.Time.day

    { Medication.template with
        Id = "1"
        Name = "cotrimoxazol"
        Components =
            [
                { Medication.productComponent with
                    Name = "cotrimoxazol"
                    Form = "drank"
                    Quantities = 1N |> ValueUnit.singleWithUnit fu |> Some
                    Divisible = Some 1N
                    Substances =
                        [
                            { Medication.substanceItem with
                                Name = "sulfamethoxazol"
                                Concentrations = [| 40N; 400N; 800N |] |> ValueUnit.withUnit cu |> Some
                                Dose =
                                    { DoseLimit.limit with
                                        DoseLimitTarget = "sulfamethoxazol" |> SubstanceLimitTarget
                                        AdjustUnit = su |> Some
                                        QuantityAdjust =
                                            MinMax.createInclIncl
                                                (27N |> ValueUnit.singleWithUnit (su |> ValueUnit.per au))
                                                (30N |> ValueUnit.singleWithUnit (su |> ValueUnit.per au))
                                    }
                                    |> Some
                            }
                            { Medication.substanceItem with
                                Name = "trimethoprim"
                                Concentrations = [| 8N; 80N; 160N |] |> ValueUnit.withUnit cu |> Some
                                Dose =
                                    { DoseLimit.limit with
                                        DoseLimitTarget = "trimethoprim" |> SubstanceLimitTarget
                                        AdjustUnit = su |> Some
                                        QuantityAdjust =
                                            MinMax.createInclIncl
                                                (6N - 6N / 10N |> ValueUnit.singleWithUnit (su |> ValueUnit.per au))
                                                (6N |> ValueUnit.singleWithUnit (su |> ValueUnit.per au))
                                    }
                                    |> Some
                            }
                        ]
                }
            ]
        Route = "or"
        OrderType = DiscontinuousOrder
        Frequencies = [| 2N |] |> ValueUnit.withUnit (Units.Count.times |> ValueUnit.per tu) |> Some
        Adjust = 10N |> ValueUnit.singleWithUnit au |> Some
        DoseCount = 1N |> ValueUnit.singleWithUnit Units.Count.times |> MinMax.createExact
        Dose =
            { DoseLimit.limit with
                DoseLimitTarget = OrderableLimitTarget
                AdjustUnit = au |> Some
                QuantityAdjust =
                    { MinMax.empty with
                        Max =
                            10N
                            |> ValueUnit.singleWithUnit (fu |> ValueUnit.per au)
                            |> Limit.inclusive
                            |> Some
                    }
            }
            |> Some
    }


let tpnComplete =
    { Medication.template with
        Id = "f1adf475-919b-4b7d-9e26-6cc502b88e42"
        Name = "samenstelling c"
        Route = "INTRAVENEUS"
        OrderType = TimedOrder
        Adjust = 11N |> ValueUnit.singleWithUnit Units.Weight.kiloGram |> Some
        Frequencies =
            1N
            |> ValueUnit.singleWithUnit (Units.Count.times |> ValueUnit.per Units.Time.day)
            |> Some
        Time =
            { MinMax.empty with
                Min = 20N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
                Max = 24N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
            }
        Dose =
            { DoseLimit.limit with
                DoseLimitTarget = OrderableLimitTarget
                AdjustUnit = Units.Weight.kiloGram |> Some
                QuantityAdjust =
                    { MinMax.empty with
                        Max =
                            (755N / 10N)
                            |> ValueUnit.singleWithUnit (Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram)
                            |> Limit.inclusive
                            |> Some
                    }
            }
            |> Some
        DoseCount =
            { MinMax.empty with
                Min = 1N |> ValueUnit.singleWithUnit Units.Count.times |> Limit.inclusive |> Some
                Max = 1N |> ValueUnit.singleWithUnit Units.Count.times |> Limit.inclusive |> Some
            }
        Components =
            [
                // Samenstelling C component
                { Medication.productComponent with
                    Name = "Samenstelling C"
                    Form = "vloeistof"
                    Quantities = 1N |> ValueUnit.singleWithUnit Units.Volume.milliLiter |> Some
                    Divisible = Some(1N)
                    Dose =
                        { DoseLimit.limit with
                            DoseLimitTarget = "Samenstelling C" |> ComponentLimitTarget
                            AdjustUnit = Units.Weight.kiloGram |> Some
                            QuantityAdjust =
                                { MinMax.empty with
                                    Min =
                                        10N
                                        |> ValueUnit.singleWithUnit (
                                            Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram
                                        )
                                        |> Limit.inclusive
                                        |> Some
                                    Max =
                                        25N
                                        |> ValueUnit.singleWithUnit (
                                            Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram
                                        )
                                        |> Limit.inclusive
                                        |> Some
                                }
                        }
                        |> Some
                    Substances =
                        [
                            { Medication.substanceItem with
                                Name = "energie"
                                Concentrations =
                                    (32N / 100N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Energy.kiloCalorie |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                            }
                            { Medication.substanceItem with
                                Name = "eiwit"
                                Concentrations =
                                    (8N / 100N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Mass.gram |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                                Dilution =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "eiwit") with
                                        Concentration =
                                            { MinMax.empty with
                                                Max =
                                                    5N / 100N
                                                    |> ValueUnit.singleWithUnit (
                                                        Units.Mass.gram |> ValueUnit.per Units.Volume.milliLiter
                                                    )
                                                    |> Limit.inclusive
                                                    |> Some
                                            }
                                    }
                                    |> Some
                            }
                            { Medication.substanceItem with
                                Name = "natrium"
                                Concentrations =
                                    (1N / 100N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                                Dilution =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "natrium") with
                                        Concentration =
                                            { MinMax.empty with
                                                Max =
                                                    (5N / 10N)
                                                    |> ValueUnit.singleWithUnit (
                                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                                    )
                                                    |> Limit.inclusive
                                                    |> Some
                                            }
                                    }
                                    |> Some
                            }
                            { Medication.substanceItem with
                                Name = "kalium"
                                Concentrations =
                                    (2N / 100N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                                Dilution =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "kalium") with
                                        Concentration =
                                            { MinMax.empty with
                                                Max =
                                                    (5N / 10N)
                                                    |> ValueUnit.singleWithUnit (
                                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                                    )
                                                    |> Limit.inclusive
                                                    |> Some
                                            }
                                    }
                                    |> Some
                            }
                            { Medication.substanceItem with
                                Name = "calcium"
                                Concentrations =
                                    (3N / 100N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                            }
                            { Medication.substanceItem with
                                Name = "fosfaat"
                                Concentrations =
                                    (2N / 100N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                            }
                            { Medication.substanceItem with
                                Name = "magnesium"
                                Concentrations =
                                    (1N / 100N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                            }
                            { Medication.substanceItem with
                                Name = "chloor"
                                Concentrations =
                                    (7N / 100N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                            }
                        ]
                }
                // NaCl 3% component
                { Medication.productComponent with
                    Name = "NaCl 3%"
                    Form = "vloeistof"
                    Quantities = 1N |> ValueUnit.singleWithUnit Units.Volume.milliLiter |> Some
                    Divisible = Some(1N)
                    Dose =
                        { DoseLimit.limit with
                            DoseLimitTarget = "NaCl 3%" |> LimitTarget.ComponentLimitTarget
                            AdjustUnit = Units.Weight.kiloGram |> Some
                            QuantityAdjust =
                                { MinMax.empty with
                                    Min =
                                        6N
                                        |> ValueUnit.singleWithUnit (
                                            Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram
                                        )
                                        |> Limit.inclusive
                                        |> Some
                                    Max =
                                        6N
                                        |> ValueUnit.singleWithUnit (
                                            Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram
                                        )
                                        |> Limit.inclusive
                                        |> Some
                                }
                        }
                        |> Some
                    Substances =
                        [
                            { Medication.substanceItem with
                                Name = "natrium"
                                Concentrations =
                                    (5N / 10N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                                Dilution =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "natrium") with
                                        Concentration =
                                            { MinMax.empty with
                                                Max =
                                                    (5N / 10N)
                                                    |> ValueUnit.singleWithUnit (
                                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                                    )
                                                    |> Limit.inclusive
                                                    |> Some
                                            }
                                    }
                                    |> Some
                            }
                            { Medication.substanceItem with
                                Name = "chloor"
                                Concentrations =
                                    (5N / 10N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                            }
                        ]
                }
                // KCl 7,4% component
                { Medication.productComponent with
                    Name = "KCl 7,4%"
                    Form = "vloeistof"
                    Quantities = 1N |> ValueUnit.singleWithUnit Units.Volume.milliLiter |> Some
                    Divisible = Some(1N)
                    Dose =
                        { DoseLimit.limit with
                            DoseLimitTarget = "KCl 7,4%" |> LimitTarget.ComponentLimitTarget
                            AdjustUnit = Units.Weight.kiloGram |> Some
                            QuantityAdjust =
                                { MinMax.empty with
                                    Min =
                                        2N
                                        |> ValueUnit.singleWithUnit (
                                            Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram
                                        )
                                        |> Limit.inclusive
                                        |> Some
                                    Max =
                                        2N
                                        |> ValueUnit.singleWithUnit (
                                            Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram
                                        )
                                        |> Limit.inclusive
                                        |> Some
                                }
                        }
                        |> Some
                    Substances =
                        [
                            { Medication.substanceItem with
                                Name = "kalium"
                                Concentrations =
                                    1N
                                    |> ValueUnit.singleWithUnit (
                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                                Dilution =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "kalium") with
                                        Concentration =
                                            { MinMax.empty with
                                                Max =
                                                    (5N / 10N)
                                                    |> ValueUnit.singleWithUnit (
                                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                                    )
                                                    |> Limit.inclusive
                                                    |> Some
                                            }
                                    }
                                    |> Some
                            }
                            { Medication.substanceItem with
                                Name = "chloor"
                                Concentrations =
                                    1N
                                    |> ValueUnit.singleWithUnit (
                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                            }
                        ]
                }
                // gluc 10% component
                { Medication.productComponent with
                    Name = "gluc 10%"
                    Form = "vloeistof"
                    Quantities = 1N |> ValueUnit.singleWithUnit Units.Volume.milliLiter |> Some
                    Divisible = Some(1N)
                    Substances =
                        [
                            { Medication.substanceItem with
                                Name = "energie"
                                Concentrations =
                                    (4N / 10N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Energy.kiloCalorie |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                            }
                            { Medication.substanceItem with
                                Name = "koolhydraat"
                                Concentrations =
                                    (1N / 10N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Mass.gram |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                            }
                        ]
                }
            ]
    }


let tpn =
    { Medication.template with
        Id = "f1adf475-919b-4b7d-9e26-6cc502b88e42"
        Name = "samenstelling c"
        Route = "INTRAVENEUS"
        OrderType = TimedOrder
        Adjust = 11N |> ValueUnit.singleWithUnit Units.Weight.kiloGram |> Some
        Frequencies =
            1N
            |> ValueUnit.singleWithUnit (Units.Count.times |> ValueUnit.per Units.Time.day)
            |> Some
        Time =
            { MinMax.empty with
                Min = 20N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
                Max = 24N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
            }
        Dose =
            { DoseLimit.limit with
                DoseLimitTarget = OrderableLimitTarget
                AdjustUnit = Units.Weight.kiloGram |> Some
                QuantityAdjust =
                    { MinMax.empty with
                        Max =
                            (755N / 10N)
                            |> ValueUnit.singleWithUnit (Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram)
                            |> Limit.inclusive
                            |> Some
                    }
            }
            |> Some
        DoseCount =
            { MinMax.empty with
                Min = 1N |> ValueUnit.singleWithUnit Units.Count.times |> Limit.inclusive |> Some
                Max = 1N |> ValueUnit.singleWithUnit Units.Count.times |> Limit.inclusive |> Some
            }
        Components =
            [
                // Samenstelling C component
                { Medication.productComponent with
                    Name = "Samenstelling C"
                    Form = "vloeistof"
                    Quantities = 1N |> ValueUnit.singleWithUnit Units.Volume.milliLiter |> Some
                    Divisible = Some(1N)
                    Dose =
                        { DoseLimit.limit with
                            DoseLimitTarget = "Samenstelling C" |> LimitTarget.ComponentLimitTarget
                            AdjustUnit = Units.Weight.kiloGram |> Some
                            QuantityAdjust =
                                { MinMax.empty with
                                    Min =
                                        10N
                                        |> ValueUnit.singleWithUnit (
                                            Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram
                                        )
                                        |> Limit.inclusive
                                        |> Some
                                    Max =
                                        25N
                                        |> ValueUnit.singleWithUnit (
                                            Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram
                                        )
                                        |> Limit.inclusive
                                        |> Some
                                }
                        }
                        |> Some
                    Substances =
                        [
                            { Medication.substanceItem with
                                Name = "eiwit"
                                Concentrations =
                                    (8N / 100N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Mass.gram |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                                Dilution =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "eiwit") with
                                        Concentration =
                                            { MinMax.empty with
                                                Max =
                                                    (5N / 100N)
                                                    |> ValueUnit.singleWithUnit (
                                                        Units.Mass.gram |> ValueUnit.per Units.Volume.milliLiter
                                                    )
                                                    |> Limit.inclusive
                                                    |> Some
                                            }
                                    }
                                    |> Some
                            }
                            { Medication.substanceItem with
                                Name = "natrium"
                                Concentrations =
                                    (1N / 100N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                                Dilution =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "natrium") with
                                        Concentration =
                                            { MinMax.empty with
                                                Max =
                                                    (5N / 10N)
                                                    |> ValueUnit.singleWithUnit (
                                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                                    )
                                                    |> Limit.inclusive
                                                    |> Some
                                            }
                                    }
                                    |> Some
                            }
                            { Medication.substanceItem with
                                Name = "kalium"
                                Concentrations =
                                    (2N / 100N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                                Dilution =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "kalium") with
                                        Concentration =
                                            { MinMax.empty with
                                                Max =
                                                    (5N / 10N)
                                                    |> ValueUnit.singleWithUnit (
                                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                                    )
                                                    |> Limit.inclusive
                                                    |> Some
                                            }
                                    }
                                    |> Some
                            }
                        ]
                }
                // NaCl 3% component
                { Medication.productComponent with
                    Name = "NaCl 3%"
                    Form = "vloeistof"
                    Quantities = 1N |> ValueUnit.singleWithUnit Units.Volume.milliLiter |> Some
                    Divisible = Some(1N)
                    Dose =
                        { DoseLimit.limit with
                            DoseLimitTarget = "NaCl 3%" |> LimitTarget.ComponentLimitTarget
                            AdjustUnit = Units.Weight.kiloGram |> Some
                            QuantityAdjust =
                                { MinMax.empty with
                                    Min =
                                        6N
                                        |> ValueUnit.singleWithUnit (
                                            Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram
                                        )
                                        |> Limit.inclusive
                                        |> Some
                                    Max =
                                        6N
                                        |> ValueUnit.singleWithUnit (
                                            Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram
                                        )
                                        |> Limit.inclusive
                                        |> Some
                                }
                        }
                        |> Some
                    Substances =
                        [
                            { Medication.substanceItem with
                                Name = "natrium"
                                Concentrations =
                                    (5N / 10N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                                Dilution =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "natrium") with
                                        Concentration =
                                            { MinMax.empty with
                                                Max =
                                                    (5N / 10N)
                                                    |> ValueUnit.singleWithUnit (
                                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                                    )
                                                    |> Limit.inclusive
                                                    |> Some
                                            }
                                    }
                                    |> Some
                            }
                        ]
                }
                // KCl 7,4% component
                { Medication.productComponent with
                    Name = "KCl 7,4%"
                    Form = "vloeistof"
                    Quantities = 1N |> ValueUnit.singleWithUnit Units.Volume.milliLiter |> Some
                    Divisible = Some(1N)
                    Dose =
                        { DoseLimit.limit with
                            DoseLimitTarget = "KCl 7,4%" |> LimitTarget.ComponentLimitTarget
                            AdjustUnit = Units.Weight.kiloGram |> Some
                            QuantityAdjust =
                                { MinMax.empty with
                                    Min =
                                        2N
                                        |> ValueUnit.singleWithUnit (
                                            Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram
                                        )
                                        |> Limit.inclusive
                                        |> Some
                                    Max =
                                        2N
                                        |> ValueUnit.singleWithUnit (
                                            Units.Volume.milliLiter |> ValueUnit.per Units.Weight.kiloGram
                                        )
                                        |> Limit.inclusive
                                        |> Some
                                }
                        }
                        |> Some
                    Substances =
                        [
                            { Medication.substanceItem with
                                Name = "kalium"
                                Concentrations =
                                    1N
                                    |> ValueUnit.singleWithUnit (
                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                                Dilution =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "kalium") with
                                        Concentration =
                                            { MinMax.empty with
                                                Max =
                                                    (5N / 10N)
                                                    |> ValueUnit.singleWithUnit (
                                                        Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                                    )
                                                    |> Limit.inclusive
                                                    |> Some
                                            }
                                    }
                                    |> Some
                            }
                        ]
                }
                // gluc 10% component
                { Medication.productComponent with
                    Name = "gluc 10%"
                    Form = "vloeistof"
                    Quantities = 1N |> ValueUnit.singleWithUnit Units.Volume.milliLiter |> Some
                    Divisible = Some(1N)
                    Substances =
                        [
                            { Medication.substanceItem with
                                Name = "koolhydraat"
                                Concentrations =
                                    (1N / 10N)
                                    |> ValueUnit.singleWithUnit (
                                        Units.Mass.gram |> ValueUnit.per Units.Volume.milliLiter
                                    )
                                    |> Some
                            }
                        ]
                }
            ]
        Quantities = None
    }


// Kaliumchloride OnceTimed scenario that previously caused
// ValueSetOverflow (746,839 values) without staged expansion
let kaliumchlorideOnceTimedText =
    """
Id: c829b3ef-0dbe-4ed4-ac36-1260414d39b5
Name: kaliumchloride
Route: INTRAVENEUS
OrderType: OnceTimedOrder
Adjust:
  Value:
    - "31"
  Unit: kg
Time:
  Min:
    Value:
      - "60"
    Unit: min
    Inclusive: true
  Max:
    Value:
      - "120"
    Unit: min
    Inclusive: true
Dose:
  DoseUnit: ml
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
  - Name: kaliumchloride
    Form: concentraat voor oplossing voor infusie
    Quantities:
      Value:
        - "1"
      Unit: ml
    Divisible: "10"
    Substances:
      - Name: kalium
        Concentrations:
          Value:
            - "1"
          Unit: mmol/ml
      - Name: chloor
        Concentrations:
          Value:
            - "1"
          Unit: mmol/ml
      - Name: kaliumchloride
        Concentrations:
          Value:
            - "1"
          Unit: mmol/ml
        Dose:
          DoseUnit: mmol
          QuantityAdjust:
            Min:
              Value:
                - "0.5"
              Unit: mmol/kg
              Inclusive: true
            Max:
              Value:
                - "0.5"
              Unit: mmol/kg
              Inclusive: true
        Dilution:
          Concentration:
            Min:
              Value:
                - "0.5"
              Unit: mmol/ml
              Inclusive: true
            Max:
              Value:
                - "0.5"
              Unit: mmol/ml
              Inclusive: true
  - Name: gluc 5%
    Form: vloeistof
    Quantities:
      Value:
        - "1"
      Unit: ml
    Divisible: "10"
    Substances:
      - Name: glucose
        Concentrations:
          Value:
            - "0.05"
          Unit: g/ml
      - Name: energie
        Concentrations:
          Value:
            - "0.2"
          Unit: kCal/ml
      - Name: koolhydraat
        Concentrations:
          Value:
            - "0.05"
          Unit: g/ml
"""


/// The kaliumchloride once timed scenario with the kaliumchloride in two strengths, 1 and 2 mmol/mL. A component
/// with two concentrations gets no median preset, so the order keeps its value lists until the prescriber picks.
let kaliumchlorideTwoStrengthsOnceTimedText =
    kaliumchlorideOnceTimedText.Replace(
        """        Concentrations:
          Value:
            - "1"
          Unit: mmol/ml""",
        """        Concentrations:
          Value:
            - "1"
            - "2"
          Unit: mmol/ml"""
    )


/// The order of the kaliumchloride once timed scenario, before any calculation.
let kaliumchlorideOnceTimed () =
    match kaliumchlorideOnceTimedText |> MedicationText.fromString with
    | Ok med ->
        match med |> Medication.toOrder testStart with
        | Ok ord -> ord
        | Error msg -> invalidOp $"kaliumchloride once timed order could not be created: %A{msg}"
    | Error errs -> invalidOp $"kaliumchloride once timed medication could not be parsed: %A{errs}"


/// Amoxicilline/clavulaanzuur powder diluted with NaCl 0,9%: two components, and two items in the
/// first whose concentrations stand in a fixed ratio of ten to one.
let amoxClavText =
    """
Id: 303000f0-98b7-4db5-a0f2-a8a7642df9fc
Name: amoxicilline/clavulaanzuur
Route: INTRAVENEUS
OrderType: DiscontinuousOrder
Adjust:
  Value:
    - "14.5"
  Unit: kg
Frequencies:
  Value:
    - "3"
  Unit: x/day
Dose:
  DoseUnit: ml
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
  - Name: amoxicilline/clavulaanzuur
    Form: poeder voor injectievloeistof
    Quantities:
      Value:
        - "10"
        - "20"
      Unit: ml
    Divisible: "10"
    Products:
      - Id: amox-clav-500-50
        FormQuantities:
          Value:
            - "10"
          Unit: ml
        Strengths:
          - Substance: amoxicilline
            Strength:
              Value:
                - "50"
              Unit: mg/ml
          - Substance: clavulaanzuur
            Strength:
              Value:
                - "5"
              Unit: mg/ml
      - Id: amox-clav-1000-200
        FormQuantities:
          Value:
            - "20"
          Unit: ml
        Strengths:
          - Substance: amoxicilline
            Strength:
              Value:
                - "50"
              Unit: mg/ml
          - Substance: clavulaanzuur
            Strength:
              Value:
                - "10"
              Unit: mg/ml
    Substances:
      - Name: amoxicilline
        Quantities:
          Value:
            - "500"
            - "1000"
          Unit: mg
        Concentrations:
          Value:
            - "50"
          Unit: mg/ml
        Dose:
          DoseUnit: mg
          PerTime:
            Max:
              Value:
                - "6000"
              Unit: mg/day
              Inclusive: true
          PerTimeAdjust:
            Min:
              Value:
                - "100"
              Unit: mg/kg/day
              Inclusive: true
            Max:
              Value:
                - "100"
              Unit: mg/kg/day
              Inclusive: true
        Dilution:
          Concentration:
            Min:
              Value:
                - "20"
              Unit: mg/ml
              Inclusive: true
            Max:
              Value:
                - "20"
              Unit: mg/ml
              Inclusive: true
      - Name: clavulaanzuur
        Quantities:
          Value:
            - "50"
            - "100"
            - "200"
          Unit: mg
        Concentrations:
          Value:
            - "5"
            - "10"
          Unit: mg/ml
        Dose:
          DoseUnit: mg
          PerTime:
            Max:
              Value:
                - "600"
              Unit: mg/day
              Inclusive: true
          PerTimeAdjust:
            Min:
              Value:
                - "10"
              Unit: mg/kg/day
              Inclusive: true
            Max:
              Value:
                - "10"
              Unit: mg/kg/day
              Inclusive: true
  - Name: NaCl 0,9%
    Form: vloeistof
    Quantities:
      Value:
        - "1"
      Unit: ml
    Divisible: "10"
    Substances:
      - Name: natrium
        Concentrations:
          Value:
            - "0.155"
          Unit: mmol/ml
      - Name: chloor
        Concentrations:
          Value:
            - "0.155"
          Unit: mmol/ml
"""


/// Amoxicilline/clavulaanzuur without the dose limit of the clavulaanzuur. With it, the ratio of the
/// clavulaanzuur dose to the amoxicilline dose leaves 5 mg/mL alone; without it both strengths, 5
/// and 10 mg/mL, survive the solve.
let amoxClavWithoutClavDoseText =
    """
Id: 303000f0-98b7-4db5-a0f2-a8a7642df9fc
Name: amoxicilline/clavulaanzuur
Route: INTRAVENEUS
OrderType: DiscontinuousOrder
Adjust:
  Value:
    - "14.5"
  Unit: kg
Frequencies:
  Value:
    - "3"
  Unit: x/day
Dose:
  DoseUnit: ml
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
  - Name: amoxicilline/clavulaanzuur
    Form: poeder voor injectievloeistof
    Quantities:
      Value:
        - "10"
        - "20"
      Unit: ml
    Divisible: "10"
    Products:
      - Id: amox-clav-500-50
        FormQuantities:
          Value:
            - "10"
          Unit: ml
        Strengths:
          - Substance: amoxicilline
            Strength:
              Value:
                - "50"
              Unit: mg/ml
          - Substance: clavulaanzuur
            Strength:
              Value:
                - "5"
              Unit: mg/ml
      - Id: amox-clav-1000-200
        FormQuantities:
          Value:
            - "20"
          Unit: ml
        Strengths:
          - Substance: amoxicilline
            Strength:
              Value:
                - "50"
              Unit: mg/ml
          - Substance: clavulaanzuur
            Strength:
              Value:
                - "10"
              Unit: mg/ml
    Substances:
      - Name: amoxicilline
        Quantities:
          Value:
            - "500"
            - "1000"
          Unit: mg
        Concentrations:
          Value:
            - "50"
          Unit: mg/ml
        Dose:
          DoseUnit: mg
          PerTime:
            Max:
              Value:
                - "6000"
              Unit: mg/day
              Inclusive: true
          PerTimeAdjust:
            Min:
              Value:
                - "100"
              Unit: mg/kg/day
              Inclusive: true
            Max:
              Value:
                - "100"
              Unit: mg/kg/day
              Inclusive: true
        Dilution:
          Concentration:
            Min:
              Value:
                - "20"
              Unit: mg/ml
              Inclusive: true
            Max:
              Value:
                - "20"
              Unit: mg/ml
              Inclusive: true
      - Name: clavulaanzuur
        Quantities:
          Value:
            - "50"
            - "100"
            - "200"
          Unit: mg
        Concentrations:
          Value:
            - "5"
            - "10"
          Unit: mg/ml
  - Name: NaCl 0,9%
    Form: vloeistof
    Quantities:
      Value:
        - "1"
      Unit: ml
    Divisible: "10"
    Substances:
      - Name: natrium
        Concentrations:
          Value:
            - "0.155"
          Unit: mmol/ml
      - Name: chloor
        Concentrations:
          Value:
            - "0.155"
          Unit: mmol/ml
"""


/// Amoxicilline/clavulaanzuur without the dose limit of the clavulaanzuur in four products, one for
/// every combination of 25 or 50 mg/mL amoxicilline with 5 or 10 mg/mL clavulaanzuur.
let amoxClavEveryCombinationText =
    """
Id: 303000f0-98b7-4db5-a0f2-a8a7642df9fc
Name: amoxicilline/clavulaanzuur
Route: INTRAVENEUS
OrderType: DiscontinuousOrder
Adjust:
  Value:
    - "14.5"
  Unit: kg
Frequencies:
  Value:
    - "3"
  Unit: x/day
Dose:
  DoseUnit: ml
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
  - Name: amoxicilline/clavulaanzuur
    Form: poeder voor injectievloeistof
    Quantities:
      Value:
        - "10"
        - "20"
      Unit: ml
    Divisible: "10"
    Products:
      - Id: amox-clav-500-50
        FormQuantities:
          Value:
            - "10"
          Unit: ml
        Strengths:
          - Substance: amoxicilline
            Strength:
              Value:
                - "50"
              Unit: mg/ml
          - Substance: clavulaanzuur
            Strength:
              Value:
                - "5"
              Unit: mg/ml
      - Id: amox-clav-250-50
        FormQuantities:
          Value:
            - "10"
          Unit: ml
        Strengths:
          - Substance: amoxicilline
            Strength:
              Value:
                - "25"
              Unit: mg/ml
          - Substance: clavulaanzuur
            Strength:
              Value:
                - "5"
              Unit: mg/ml
      - Id: amox-clav-500-200
        FormQuantities:
          Value:
            - "20"
          Unit: ml
        Strengths:
          - Substance: amoxicilline
            Strength:
              Value:
                - "25"
              Unit: mg/ml
          - Substance: clavulaanzuur
            Strength:
              Value:
                - "10"
              Unit: mg/ml
      - Id: amox-clav-1000-200
        FormQuantities:
          Value:
            - "20"
          Unit: ml
        Strengths:
          - Substance: amoxicilline
            Strength:
              Value:
                - "50"
              Unit: mg/ml
          - Substance: clavulaanzuur
            Strength:
              Value:
                - "10"
              Unit: mg/ml
    Substances:
      - Name: amoxicilline
        Quantities:
          Value:
            - "250"
            - "500"
            - "1000"
          Unit: mg
        Concentrations:
          Value:
            - "25"
            - "50"
          Unit: mg/ml
        Dose:
          DoseUnit: mg
          PerTime:
            Max:
              Value:
                - "6000"
              Unit: mg/day
              Inclusive: true
          PerTimeAdjust:
            Min:
              Value:
                - "100"
              Unit: mg/kg/day
              Inclusive: true
            Max:
              Value:
                - "100"
              Unit: mg/kg/day
              Inclusive: true
        Dilution:
          Concentration:
            Min:
              Value:
                - "20"
              Unit: mg/ml
              Inclusive: true
            Max:
              Value:
                - "20"
              Unit: mg/ml
              Inclusive: true
      - Name: clavulaanzuur
        Quantities:
          Value:
            - "50"
            - "100"
            - "200"
          Unit: mg
        Concentrations:
          Value:
            - "5"
            - "10"
          Unit: mg/ml
  - Name: NaCl 0,9%
    Form: vloeistof
    Quantities:
      Value:
        - "1"
      Unit: ml
    Divisible: "10"
    Substances:
      - Name: natrium
        Concentrations:
          Value:
            - "0.155"
          Unit: mmol/ml
      - Name: chloor
        Concentrations:
          Value:
            - "0.155"
          Unit: mmol/ml
"""


/// A 5 mg prednisolon tablet dividable in quarters, 1 to 2 mg/kg for 30 kg: 6 to 12 tablets on a
/// quarter grid, 25 values.
let prednisolonText =
    """
Id: 2b1e1c1a-0000-4000-8000-000000001302
Name: prednisolon
Route: ORAAL
OrderType: DiscontinuousOrder
Adjust:
  Value:
    - "30"
  Unit: kg
Frequencies:
  Value:
    - "1"
  Unit: x/day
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
  - Name: prednisolon
    Form: tablet
    Quantities:
      Value:
        - "1"
      Unit: stuk
    Divisible: "4"
    Substances:
      - Name: prednisolon
        Concentrations:
          Value:
            - "5"
          Unit: mg/stuk
        Dose:
          QuantityAdjust:
            Min:
              Value:
                - "1"
              Unit: mg/kg
              Inclusive: true
            Max:
              Value:
                - "2"
              Unit: mg/kg
              Inclusive: true
"""


/// Fully populated medication for testing all Medication fields
let fullMedication =
    let volUnit = Units.Volume.milliLiter
    let massUnit = Units.Mass.milliGram
    let weightUnit = Units.Weight.kiloGram
    let timeUnit = Units.Time.day
    let concUnit = massUnit |> ValueUnit.per volUnit
    let volAdjUnit = volUnit |> ValueUnit.per weightUnit
    let molarConcUnit = Units.Molar.milliMole |> ValueUnit.per volUnit

    { Medication.template with
        Id = "full-med-test-001"
        Name = "Test Medication Complete"
        Quantity =
            { MinMax.empty with
                Min = 10N |> ValueUnit.singleWithUnit volUnit |> Limit.inclusive |> Some
                Max = 100N |> ValueUnit.singleWithUnit volUnit |> Limit.inclusive |> Some
            }
        QuantityAdjust =
            { MinMax.empty with
                Min = 1N |> ValueUnit.singleWithUnit volAdjUnit |> Limit.inclusive |> Some
                Max = 20N |> ValueUnit.singleWithUnit volAdjUnit |> Limit.inclusive |> Some
            }
        Quantities = 50N |> ValueUnit.singleWithUnit volUnit |> Some
        Route = "INTRAVENEUS"
        OrderType = TimedOrder
        Frequencies =
            [| 1N; 2N |]
            |> ValueUnit.withUnit (Units.Count.times |> ValueUnit.per timeUnit)
            |> Some
        Time =
            { MinMax.empty with
                Min = 30N |> ValueUnit.singleWithUnit Units.Time.minute |> Limit.inclusive |> Some
                Max = 120N |> ValueUnit.singleWithUnit Units.Time.minute |> Limit.inclusive |> Some
            }
        Dose =
            { DoseLimit.limit with
                DoseLimitTarget = OrderableLimitTarget
                Quantity =
                    { MinMax.empty with
                        Min = 5N |> ValueUnit.singleWithUnit volUnit |> Limit.inclusive |> Some
                        Max = 10N |> ValueUnit.singleWithUnit volUnit |> Limit.inclusive |> Some
                    }
            }
            |> Some
        Div = Some 2N
        // a 50 mL orderable in doses of 5 to 10 mL takes 5 to 10 doses
        DoseCount =
            { MinMax.empty with
                Min = 5N |> ValueUnit.singleWithUnit Units.Count.times |> Limit.inclusive |> Some
                Max = 10N |> ValueUnit.singleWithUnit Units.Count.times |> Limit.inclusive |> Some
            }
        Adjust = 15N |> ValueUnit.singleWithUnit weightUnit |> Some
        Components =
            [
                // Main component with all fields populated
                { Medication.productComponent with
                    Name = "Main Component"
                    Form = "infuusvloeistof"
                    Quantities = 1N |> ValueUnit.singleWithUnit volUnit |> Some
                    Divisible = Some 10N
                    Dose =
                        { DoseLimit.limit with
                            DoseLimitTarget = "Main Component" |> ComponentLimitTarget
                            AdjustUnit = weightUnit |> Some
                            // the orderable holds 10 mL of this component in 50 mL, so a dose of 5 to
                            // 10 mL holds 1 to 2 mL of it, 0.07 to 0.13 mL/kg for 15 kg, within the
                            // limits of 0.05 to 0.2 mL/kg
                            QuantityAdjust =
                                { MinMax.empty with
                                    Min = (1N / 20N) |> ValueUnit.singleWithUnit volAdjUnit |> Limit.inclusive |> Some
                                    Max = (1N / 5N) |> ValueUnit.singleWithUnit volAdjUnit |> Limit.inclusive |> Some
                                }
                        }
                        |> Some
                    Dilution =
                        { SolutionRule.DilutionLimit.create (DilutionTarget.Component "Main Component") with
                            Quantity =
                                { MinMax.empty with
                                    Min = 10N |> ValueUnit.singleWithUnit volUnit |> Limit.inclusive |> Some
                                    Max = 50N |> ValueUnit.singleWithUnit volUnit |> Limit.inclusive |> Some
                                }
                        }
                        |> Some
                    Substances =
                        [
                            { Medication.substanceItem with
                                Name = "Active Substance"
                                Concentrations = 10N |> ValueUnit.singleWithUnit concUnit |> Some
                                Dose =
                                    { DoseLimit.limit with
                                        DoseLimitTarget = "Active Substance" |> SubstanceLimitTarget
                                        AdjustUnit = weightUnit |> Some
                                        PerTimeAdjust =
                                            { MinMax.empty with
                                                Min =
                                                    1N
                                                    |> ValueUnit.singleWithUnit (
                                                        massUnit |> ValueUnit.per weightUnit |> ValueUnit.per timeUnit
                                                    )
                                                    |> Limit.inclusive
                                                    |> Some
                                                Max =
                                                    10N
                                                    |> ValueUnit.singleWithUnit (
                                                        massUnit |> ValueUnit.per weightUnit |> ValueUnit.per timeUnit
                                                    )
                                                    |> Limit.inclusive
                                                    |> Some
                                            }
                                    }
                                    |> Some
                                Dilution =
                                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "Active Substance") with
                                        Concentration =
                                            { MinMax.empty with
                                                Min =
                                                    (5N / 10N)
                                                    |> ValueUnit.singleWithUnit concUnit
                                                    |> Limit.inclusive
                                                    |> Some
                                                Max = 2N |> ValueUnit.singleWithUnit concUnit |> Limit.inclusive |> Some
                                            }
                                    }
                                    |> Some
                            }
                        ]
                }
                // Second component (diluent) for completeness
                { Medication.productComponent with
                    Name = "Diluent Component"
                    Form = "vloeistof"
                    Quantities = 1N |> ValueUnit.singleWithUnit volUnit |> Some
                    Divisible = Some 1N
                    Substances =
                        [
                            { Medication.substanceItem with
                                Name = "natrium"
                                Concentrations = (154N / 1000N) |> ValueUnit.singleWithUnit molarConcUnit |> Some
                            }
                        ]
                }
            ]
    }


/// The fully populated medication with a dose count of 1 to 2, which a 50 mL orderable in doses of
/// 5 to 10 mL cannot have: an order that cannot be solved.
let overConstrained =
    { fullMedication with
        DoseCount =
            { MinMax.empty with
                Min = 1N |> ValueUnit.singleWithUnit Units.Count.times |> Limit.inclusive |> Some
                Max = 2N |> ValueUnit.singleWithUnit Units.Count.times |> Limit.inclusive |> Some
            }
    }


/// The medication with the named component changed by f.
let mapComponent cmpName f (med: Types.Medication) =
    { med with Components = med.Components |> List.map (fun c -> if c.Name = cmpName then f c else c) }


/// The medication with the substances of the named component changed by f.
let mapSubstances cmpName f med =
    med
    |> mapComponent cmpName (fun c -> { c with Substances = c.Substances |> List.map f })


/// The medication with a third component, NaCl 0,9%, a copy of its last component with only natrium
/// 0,154 mmol/mL and no limits of its own.
let withNaCl (med: Types.Medication) =
    let last = med.Components |> List.last

    let natrium =
        { Medication.substanceItem with
            Name = "natrium"
            Concentrations =
                (154N / 1000N)
                |> ValueUnit.singleWithUnit (Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter)
                |> Some
        }

    { med with
        Components =
            med.Components
            @ [
                { last with
                    Name = "NaCl 0,9%"
                    Dose = None
                    Substances = [ natrium ]
                }
            ]
    }


/// The tpn with the kalium of KCl 7,4% at most 0,04 mmol/mL, below the 0,02 to 0,06 mmol/mL the
/// component allows: a concentration limit that binds.
let tpnKaliumConcentrationBinding =
    tpn
    |> mapSubstances
        "KCl 7,4%"
        (fun sub ->
            match sub.Dilution with
            | Some sl when sub.Name = "kalium" ->
                { sub with
                    Dilution =
                        { sl with
                            Concentration =
                                { sl.Concentration with
                                    Max =
                                        (4N / 100N)
                                        |> ValueUnit.singleWithUnit (
                                            Units.Molar.milliMole |> ValueUnit.per Units.Volume.milliLiter
                                        )
                                        |> Limit.inclusive
                                        |> Some
                                }
                        }
                        |> Some
                }
            | _ -> sub
        )


/// The tpn with the kalium of KCl 7,4% at most 0,09 mmol/kg/uur, where its 2 mL/kg over 20 to 24 uur
/// runs at 0,083 to 0,1 mmol/kg/uur: an item rate limit that binds.
let tpnKaliumRateBinding =
    let du =
        Units.Molar.milliMole
        |> ValueUnit.per Units.Weight.kiloGram
        |> ValueUnit.per Units.Time.hour

    tpn
    |> mapSubstances
        "KCl 7,4%"
        (fun sub ->
            if sub.Name = "kalium" then
                { sub with
                    Dose =
                        { DoseLimit.limit with
                            DoseLimitTarget = "kalium" |> LimitTarget.SubstanceLimitTarget
                            AdjustUnit = Units.Weight.kiloGram |> Some
                            RateAdjust =
                                { MinMax.empty with
                                    Max = (9N / 100N) |> ValueUnit.singleWithUnit du |> Limit.inclusive |> Some
                                }
                        }
                        |> Some
                }
            else
                sub
        )


/// The morfCont with NaCl 0,9%: continuous with three components, the morfine in two strengths. The
/// natrium is fixed at 1,54 mmol, 10 mL, so the two diluents do not offer each other every volume.
let morfContWithNaCl =
    morfCont
    |> withNaCl
    |> mapSubstances
        "NaCl 0,9%"
        (fun sub ->
            { sub with
                Dilution =
                    { SolutionRule.DilutionLimit.create (DilutionTarget.Substance "natrium") with
                        Quantity =
                            (154N / 100N)
                            |> ValueUnit.singleWithUnit Units.Molar.milliMole
                            |> MinMax.createExact
                    }
                    |> Some
            }
        )


/// The morfCont with NaCl 0,9% and the morfine in one strength, 1 mg/mL.
let morfContWithNaClOneStrength =
    morfContWithNaCl
    |> mapSubstances
        "morfine"
        (fun sub ->
            if sub.Name = "morfin" then
                { sub with
                    Concentrations =
                        1N
                        |> ValueUnit.singleWithUnit (Units.Mass.milliGram |> ValueUnit.per Units.Volume.milliLiter)
                        |> Some
                }
            else
                sub
        )


/// The morfCont in 20, 50 or 100 mL, with the morfine in one strength, 10 mg/mL, and no exact morfine quantity. Each
/// component has one concentration. The order is continuous, so it gets no median preset.
let morfContVolumes =
    { morfCont with Quantities = [| 20N; 50N; 100N |] |> ValueUnit.withUnit Units.Volume.milliLiter |> Some }
    |> mapSubstances
        "morfine"
        (fun sub ->
            { sub with
                Concentrations =
                    [| 10N |]
                    |> ValueUnit.withUnit (Units.Mass.milliGram |> ValueUnit.per Units.Volume.milliLiter)
                    |> Some
                Dilution = sub.Dilution |> Option.map (fun d -> { d with Quantity = MinMax.empty })
            }
        )


/// morfContVolumes with 10 mg morfine, so the concentration follows from the volume: 0,5, 0,2 or 0,1 mg/mL.
let morfContVolumesTenMg =
    morfContVolumes
    |> mapSubstances
        "morfine"
        (fun sub ->
            { sub with
                Dilution =
                    sub.Dilution
                    |> Option.map (fun d ->
                        { d with
                            Quantity = 10N |> ValueUnit.singleWithUnit Units.Mass.milliGram |> MinMax.createExact
                        }
                    )
            }
        )


/// morfContVolumes with the norm rate in microg/kg/uur.
let morfContWithNormRate normRate =
    let du =
        Units.Mass.microGram
        |> ValueUnit.per Units.Weight.kiloGram
        |> ValueUnit.per Units.Time.hour

    morfContVolumes
    |> mapSubstances
        "morfine"
        (fun sub ->
            { sub with
                Dose =
                    sub.Dose
                    |> Option.map (fun d ->
                        { d with RateAdjust = normRate |> ValueUnit.singleWithUnit du |> MinMax.createExact }
                    )
            }
        )


/// morfContWithNormRate at 20 microg/kg/uur: a continuous order with a norm rate, which gets no median preset.
let morfContNormRate = morfContWithNormRate 20N


/// morfContVolumes with the orderable dose rate fixed at 1 mL/uur, as the standard infusions of a neonatal patient
/// set it. The morfine concentration and the morfine dose rate are left to choose.
let morfContFixedRate =
    { morfContVolumes with
        Dose =
            { DoseLimit.limit with
                DoseLimitTarget = OrderableLimitTarget
                Rate =
                    1N
                    |> ValueUnit.singleWithUnit (Units.Volume.milliLiter |> ValueUnit.per Units.Time.hour)
                    |> MinMax.createExact
            }
            |> Some
    }


/// The amfo with NaCl 0,9%, the amfotericine b liposomaal in two strengths, 2 and 4 mg/mL, as a timed
/// order over one to two hours.
let amfoWithNaClTwoStrengthsTimed =
    let med =
        amfo
        |> withNaCl
        |> mapSubstances
            "amfotericine b liposomaal"
            (fun sub ->
                if sub.Name = "amfotericine b liposomaal" then
                    { sub with
                        Concentrations =
                            [| 2N; 4N |]
                            |> ValueUnit.withUnit (Units.Mass.milliGram |> ValueUnit.per Units.Volume.milliLiter)
                            |> Some
                    }
                else
                    sub
            )

    { med with
        OrderType = TimedOrder
        Time =
            { MinMax.empty with
                Min = 1N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
                Max = 2N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
            }
    }


/// Amfo with the amfotericine b liposomaal in two strengths, 2 and 4 mg/mL. A component with two
/// concentrations gets no median preset, so the order keeps its value lists until the prescriber picks.
let amfoTwoStrengths =
    amfo
    |> mapSubstances
        "amfotericine b liposomaal"
        (fun sub ->
            if sub.Name = "amfotericine b liposomaal" then
                { sub with
                    Concentrations =
                        [| 2N; 4N |]
                        |> ValueUnit.withUnit (Units.Mass.milliGram |> ValueUnit.per Units.Volume.milliLiter)
                        |> Some
                }
            else
                sub
        )


/// amfoTwoStrengths with the norm dose of 4 mg/kg/dag: a norm dose on a component in two concentrations.
let amfoTwoStrengthsNorm =
    let du =
        Units.Mass.milliGram
        |> ValueUnit.per Units.Weight.kiloGram
        |> ValueUnit.per Units.Time.day

    amfoTwoStrengths
    |> mapSubstances
        "amfotericine b liposomaal"
        (fun sub ->
            if sub.Name = "amfotericine b liposomaal" then
                { sub with
                    Dose =
                        sub.Dose
                        |> Option.map (fun d ->
                            { d with PerTimeAdjust = 4N |> ValueUnit.singleWithUnit du |> MinMax.createExact }
                        )
                }
            else
                sub
        )


/// amfoTwoStrengths as a timed order over one to two hours: its dose quantity is a list until it is
/// picked, so its rate stays a range until then.
let amfoTwoStrengthsTimed =
    { amfoTwoStrengths with
        OrderType = TimedOrder
        Time =
            { MinMax.empty with
                Min = 1N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
                Max = 2N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
            }
    }


/// amfoTwoStrengths as a timed order over exactly one hour: its dose quantity is a list until it is
/// picked, and each dose quantity has one rate.
let amfoTwoStrengthsTimedOneHour =
    { amfoTwoStrengthsTimed with
        Time =
            { MinMax.empty with
                Min = 1N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
                Max = 1N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
            }
    }


/// Amfo as a timed order over one to two hours. Each component has one concentration, so the order gets the
/// median preset with a single dose quantity and a single rate.
let amfoTimed =
    { amfo with
        OrderType = TimedOrder
        Time =
            { MinMax.empty with
                Min = 1N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
                Max = 2N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
            }
    }


/// Amfo given once, without a frequency, with a dose of 3 to 5 mg/kg in place of the dose per day. Each component
/// has one concentration, so the order gets the median preset.
let amfoOnce =
    let mgPerKg = Units.Mass.milliGram |> ValueUnit.per Units.Weight.kiloGram

    { amfo with
        OrderType = OnceOrder
        Frequencies = None
    }
    |> mapSubstances
        "amfotericine b liposomaal"
        (fun sub ->
            if sub.Name = "amfotericine b liposomaal" then
                { sub with
                    Dose =
                        sub.Dose
                        |> Option.map (fun d ->
                            { d with
                                PerTimeAdjust = MinMax.empty
                                QuantityAdjust =
                                    MinMax.createInclIncl
                                        (3N |> ValueUnit.singleWithUnit mgPerKg)
                                        (5N |> ValueUnit.singleWithUnit mgPerKg)
                            }
                        )
                }
            else
                sub
        )


/// morfCont with NaCl 0,9% as a timed order, once a day over 20 to 24 uur: its dose quantity has
/// one value, 50 mL, from the start, so its rate gets its list at once.
let morfTimedWithNaCl =
    { (morfCont |> withNaCl) with
        OrderType = TimedOrder
        Frequencies =
            Units.Count.times
            |> ValueUnit.per Units.Time.day
            |> ValueUnit.singleWithValue 1N
            |> Some
        Time =
            { MinMax.empty with
                Min = 20N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
                Max = 24N |> ValueUnit.singleWithUnit Units.Time.hour |> Limit.inclusive |> Some
            }
    }


/// NaCl 0,9% for an adult: 1000 mL over 2 to 20 uur, a timed order whose rate runs from 50 to
/// 500 mL/uur, more values than a cap keeps.
let naclLargeRateText =
    """
Id: nacl-large-rate
Name: NaCl 0,9%
Route: INTRAVENEUS
OrderType: TimedOrder
Adjust:
  Value:
    - "70"
  Unit: kg
Frequencies:
  Value:
    - "1"
  Unit: x/day
Time:
  Min:
    Value:
      - "120"
    Unit: min
    Inclusive: true
  Max:
    Value:
      - "1200"
    Unit: min
    Inclusive: true
Dose:
  DoseUnit: ml
  Quantity:
    Min:
      Value:
        - "1000"
      Unit: ml
      Inclusive: true
    Max:
      Value:
        - "1000"
      Unit: ml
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
  - Name: NaCl 0,9%
    Form: infuusvloeistof
    Quantities:
      Value:
        - "1"
      Unit: ml
    Divisible: "1"
    Substances:
      - Name: natrium
        Concentrations:
          Value:
            - "0.154"
          Unit: mmol/ml
"""


/// Tranexaminezuur 100 mg/mL diluted with NaCl 0,9% for an infant of 11.5 kg: two components, one dose count
/// and a concentration of at least 1 mg/mL in the orderable. A solve leaves orderable quantities that only a
/// pair of component quantities below that concentration gives.
let tranexaminezuurText =
    """
Id: 9fdde3b1-0a1b-47d2-8b99-650c8c422112
Name: tranexaminezuur
Route: INTRAVENEUS
OrderType: DiscontinuousOrder
Adjust:
  Value:
    - "11.5"
  Unit: kg
Frequencies:
  Value:
    - "3"
    - "4"
  Unit: x/day
Dose:
  DoseUnit: ml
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
  - Name: tranexaminezuur
    Form: injectievloeistof
    Quantities:
      Value:
        - "1"
      Unit: ml
    Divisible: "10"
    Products:
      - Id: "5983"
        FormQuantities:
          Value:
            - "1"
          Unit: ml
        Strengths:
          - Substance: tranexaminezuur
            Strength:
              Value:
                - "100"
              Unit: mg/ml
    Substances:
      - Name: tranexaminezuur
        Concentrations:
          Value:
            - "100"
          Unit: mg/ml
        Dose:
          DoseUnit: mg
          AdjustUnit: kg
          PerTimeAdjust:
            Min:
              Value:
                - "25"
              Unit: mg/kg/day
              Inclusive: true
            Max:
              Value:
                - "25"
              Unit: mg/kg/day
              Inclusive: true
        Dilution:
          Concentration:
            Min:
              Value:
                - "1"
              Unit: mg/ml
              Inclusive: true
            Max:
              Value:
                - "20"
              Unit: mg/ml
              Inclusive: true
  - Name: NaCl 0,9%
    Form: infusievloeistof
    Quantities:
      Value:
        - "1"
      Unit: ml
    Divisible: "10"
    Products:
      - Id: NaCl 0,9%
        FormQuantities:
          Value:
            - "1"
          Unit: ml
        Strengths:
          - Substance: natrium
            Strength:
              Value:
                - "0.155"
              Unit: mmol/ml
          - Substance: chloor
            Strength:
              Value:
                - "0.155"
              Unit: mmol/ml
    Substances:
      - Name: natrium
        Concentrations:
          Value:
            - "0.155"
          Unit: mmol/ml
      - Name: chloor
        Concentrations:
          Value:
            - "0.155"
          Unit: mmol/ml
"""


/// The tranexaminezuur with a second product of 50 mg/mL, so the tranexaminezuur comes in two strengths, 50
/// and 100 mg/mL. A component with two concentrations gets no median preset, so the order keeps its value lists
/// until the prescriber picks. The minimum concentration is 5 mg/mL in place of 1, which leaves fewer volumes and
/// keeps the tests fast.
let tranexaminezuurTwoStrengthsText =
    tranexaminezuurText
        .Replace(
            """              Unit: mg/ml
    Substances:
      - Name: tranexaminezuur""",
            """              Unit: mg/ml
      - Id: "5984"
        FormQuantities:
          Value:
            - "1"
          Unit: ml
        Strengths:
          - Substance: tranexaminezuur
            Strength:
              Value:
                - "50"
              Unit: mg/ml
    Substances:
      - Name: tranexaminezuur"""
        )
        .Replace(
            """        Concentrations:
          Value:
            - "100"
          Unit: mg/ml""",
            """        Concentrations:
          Value:
            - "50"
            - "100"
          Unit: mg/ml"""
        )
        .Replace(
            """          Concentration:
            Min:
              Value:
                - "1"
""",
            """          Concentration:
            Min:
              Value:
                - "5"
"""
        )


/// Hydrocortison intravenous, given once to a patient of 14.5 kg, as a use case logged it: its
/// solution rule gives the dose count a minimum of 1 and no maximum, so the dose count is free.
let hydrocortisonIvText =
    """
Id: 7547eb68-ff3d-4f46-9846-672210fc429d
Name: hydrocortison
Route: INTRAVENEUS
OrderType: OnceOrder
Quantities:
  Value:
    - "5"
    - "10"
    - "50"
    - "100"
  Unit: ml
Adjust:
  Value:
    - "14.5"
  Unit: kg
Dose:
  DoseUnit: ml
DoseCount:
  Min:
    Value:
      - "1"
    Unit: x
    Inclusive: true
Components:
  - Name: hydrocortison
    Form: poeder voor injectievloeistof
    Quantities:
      Value:
        - "2"
      Unit: ml
    Divisible: "10"
    Products:
      - Id: "1112"
        FormQuantities:
          Value:
            - "2"
          Unit: ml
        Strengths:
          - Substance: hydrocortison
            Strength:
              Value:
                - "50"
              Unit: mg/ml
    Substances:
      - Name: hydrocortison
        Quantities:
          Value:
            - "100"
          Unit: mg
        Concentrations:
          Value:
            - "50"
          Unit: mg/ml
        Dose:
          DoseUnit: mg
          AdjustUnit: kg
          QuantityAdjust:
            Min:
              Value:
                - "2"
              Unit: mg/kg
              Inclusive: true
            Max:
              Value:
                - "2"
              Unit: mg/kg
              Inclusive: true
        Dilution:
          Quantity:
            Max:
              Value:
                - "100"
              Unit: mg
              Inclusive: true
          Concentration:
            Max:
              Value:
                - "50"
              Unit: mg/ml
              Inclusive: true
  - Name: NaCl 0,9%
    Form: vloeistof
    Quantities:
      Value:
        - "1"
      Unit: ml
    Divisible: "10"
    Products:
      - Id: NaCl 0,9%
        FormQuantities:
          Value:
            - "1"
          Unit: ml
        Strengths:
          - Substance: natrium
            Strength:
              Value:
                - "0.155"
              Unit: mmol/ml
          - Substance: chloor
            Strength:
              Value:
                - "0.155"
              Unit: mmol/ml
    Substances:
      - Name: natrium
        Concentrations:
          Value:
            - "0.155"
          Unit: mmol/ml
      - Name: chloor
        Concentrations:
          Value:
            - "0.155"
          Unit: mmol/ml
"""


/// Fenobarbital intravenous for a child of 17 kg, diluted with NaCl 0,9%: four concentrations and a dilution
/// limit of 0.1 to 0.5 mg/mL. The min/max calculation of this order loops when equations with increments
/// get priority in the solver queue.
let fenobarbitalIvText =
    """
Id: 588ab694-0ba9-417f-94f5-b39871734fb2
Name: fenobarbital
Route: INTRAVENEUS
OrderType: DiscontinuousOrder
Adjust:
  Value:
    - "17"
  Unit: kg
Frequencies:
  Value:
    - "1"
    - "2"
  Unit: x/day
Dose:
  DoseUnit: ml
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
  - Name: fenobarbital
    Form: injectievloeistof
    Quantities:
      Value:
        - "1"
      Unit: ml
    Divisible: "10"
    Products:
      - Id: "104809"
        FormQuantities:
          Value:
            - "1"
          Unit: ml
        Strengths:
          - Substance: propyleenglycol
            Strength:
              Value:
                - "350"
              Unit: mg/ml
          - Substance: ethanol
            Strength:
              Value:
                - "255"
              Unit: mg/ml
          - Substance: fenobarbital
            Strength:
              Value:
                - "50"
              Unit: mg/ml
      - Id: "104817"
        FormQuantities:
          Value:
            - "1"
          Unit: ml
        Strengths:
          - Substance: propyleenglycol
            Strength:
              Value:
                - "363"
              Unit: mg/ml
          - Substance: ethanol
            Strength:
              Value:
                - "240"
              Unit: mg/ml
          - Substance: fenobarbital
            Strength:
              Value:
                - "100"
              Unit: mg/ml
      - Id: "139351"
        FormQuantities:
          Value:
            - "1"
          Unit: ml
        Strengths:
          - Substance: propyleenglycol
            Strength:
              Value:
                - "363"
              Unit: mg/ml
          - Substance: ethanol
            Strength:
              Value:
                - "240"
              Unit: mg/ml
          - Substance: fenobarbital
            Strength:
              Value:
                - "25"
              Unit: mg/ml
    Substances:
      - Name: propyleenglycol
        Concentrations:
          Value:
            - "350"
            - "363"
          Unit: mg/ml
      - Name: ethanol
        Concentrations:
          Value:
            - "255"
            - "240"
          Unit: mg/ml
      - Name: fenobarbital
        Concentrations:
          Value:
            - "50"
            - "100"
            - "10"
            - "25"
          Unit: mg/ml
        Dose:
          DoseUnit: mg
          AdjustUnit: kg
          PerTimeAdjust:
            Min:
              Value:
                - "3"
              Unit: mg/kg/day
              Inclusive: true
            Max:
              Value:
                - "7"
              Unit: mg/kg/day
              Inclusive: true
        Dilution:
          Concentration:
            Min:
              Value:
                - "0.1"
              Unit: mg/ml
              Inclusive: true
            Max:
              Value:
                - "0.5"
              Unit: mg/ml
              Inclusive: true
  - Name: NaCl 0,9%
    Form: infusievloeistof
    Quantities:
      Value:
        - "1"
      Unit: ml
    Divisible: "10"
    Products:
      - Id: NaCl 0,9%
        FormQuantities:
          Value:
            - "1"
          Unit: ml
        Strengths:
          - Substance: natrium
            Strength:
              Value:
                - "0.155"
              Unit: mmol/ml
          - Substance: chloor
            Strength:
              Value:
                - "0.155"
              Unit: mmol/ml
    Substances:
      - Name: natrium
        Concentrations:
          Value:
            - "0.155"
          Unit: mmol/ml
      - Name: chloor
        Concentrations:
          Value:
            - "0.155"
          Unit: mmol/ml
"""


/// The medication without any per kg or per m2 limit, so its order has no adjusted constraint.
let absolute (med: Medication) =
    let strip =
        Option.map (fun (dl: DoseLimit) ->
            { dl with
                QuantityAdjust = MinMax.empty
                PerTimeAdjust = MinMax.empty
                RateAdjust = MinMax.empty
            }
        )

    { med with
        Dose = med.Dose |> strip
        Components =
            med.Components
            |> List.map (fun c ->
                { c with
                    Dose = c.Dose |> strip
                    Substances = c.Substances |> List.map (fun s -> { s with Dose = s.Dose |> strip })
                }
            )
    }


/// The FormRoute rows that mark the route and the form of every component of the orders for the totals, so
/// that each of the orders counts in the totals.
let totalsFormRoutes (ords: Order[]) : FormRoute[] =
    [|
        for o in ords do
            for c in o.Orderable.Components do
                {
                    Route = o.Route
                    Form = c.Form
                    Unit = c |> Totals.formUnit
                    DoseUnit = NoUnit
                    MinDoseQty = None
                    MaxDoseQty = None
                    MinDoseQtyPerKg = None
                    MaxDoseQtyPerKg = None
                    Divisibility = None
                    Timed = false
                    Reconstitute = false
                    IsSolution = false
                    Totals = true
                }
    |]
