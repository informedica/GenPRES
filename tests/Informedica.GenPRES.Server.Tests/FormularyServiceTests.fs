/// The formulary names the sources of its dose rules.
module Informedica.GenPRES.Server.Tests.FormularyServiceTests

open Expecto
open Expecto.Flip
open Informedica.GenCore.Lib.Ranges
open Informedica.GenForm.Lib
open ServerApi


/// A paracetamol dose rule with the id and the source.
let doseRule id source : DoseRule =
    {
        Id = HashId.ofFields [ id ]
        DataId = RuleDataId.empty
        SortNo = 0
        Source = source
        SourceText = ""
        Indication = "Milde pijn en koorts"
        Generic =
            {
                Label = GenericLabel.Shorthand "paracetamol"
                Form = PharmaceuticalForm.Solid "tablet"
                Products = []
            }
        Route = "ORAAL"
        PatientText = ""
        PatientCategory = PatientCategory.empty
        ScheduleText = ""
        DoseType = DoseType.Discontinuous ""
        AdjustUnit = None
        Frequencies = None
        AdministrationTime = MinMax.empty
        IntervalTime = MinMax.empty
        Duration = MinMax.empty
        FormLimit = None
        ComponentLimits = [||]
        RenalRuleSource = None
        Validated = None
        Check =
            {
                FreqCheck = None
                DoseCheck = None
            }
    }


[<Tests>]
let tests =
    testList
        "FormularyService.sourceNames"
        [

            test "no rules give no names" { [||] |> FormularyService.sourceNames |> Expect.isEmpty "no names" }

            test "a Kinderformularium rule gives Kinderformularium" {
                [| doseRule "1" (Source.identified "NKF") |]
                |> FormularyService.sourceNames
                |> Expect.equal "the name" [| "Kinderformularium" |]
            }

            test "rules of one source give the name once" {
                [|
                    doseRule "1" (Source.identified "NKF")
                    doseRule "2" (Source.identified "NKF")
                |]
                |> FormularyService.sourceNames
                |> Expect.equal "one name" [| "Kinderformularium" |]
            }

            test "rules of several sources give each name once in the order of the rules" {
                [|
                    doseRule "1" (Source.identified "FTK")
                    doseRule "2" (Source.other "")
                    doseRule "3" (Source.identified "FTK")
                    doseRule "4" (Source.identified "NKF")
                |]
                |> FormularyService.sourceNames
                |> Expect.equal "the names" [| "Farmacotherapeutisch Kompas"; "Lokaal"; "Kinderformularium" |]
            }
        ]
