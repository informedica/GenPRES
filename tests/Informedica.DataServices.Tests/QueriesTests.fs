module QueriesTests

open Expecto
open Expecto.Flip
open Informedica.DataServices.Lib


[<Tests>]
let tests =
    testList
        "Queries"
        [
            test "the schema and the parameter ids are filled in, the hospital number stays a parameter" {
                let queries =
                    {
                        Admissions = "SELECT * FROM {schema}.A\nWHERE Hn = @hn"
                        Signals =
                            "SELECT * FROM {schema}.S WHERE Hn = @hn AND (N IN ({numberIds}) OR D IN ({dateIds}) OR T IN ({textIds}))"
                        Users = "SELECT * FROM {schema}.U WHERE L = @login"
                        ActivePatient = "SELECT * FROM {schema}.O WHERE L = @login AND T >= @since"
                    }
                    |> Queries.forSchema "demo" MappingTests.ids

                queries.Signals
                |> Expect.equal
                    "the signals query"
                    "SELECT * FROM demo.S WHERE Hn = @hn AND (N IN (54, 42, 3640, 3641, 50, 51, 52, 53, 55, 56) OR D IN (47) OR T IN (5373))"

                [ queries.Admissions; queries.Users; queries.ActivePatient ]
                |> Expect.equal
                    "the other queries"
                    [
                        "SELECT * FROM demo.A\nWHERE Hn = @hn"
                        "SELECT * FROM demo.U WHERE L = @login"
                        "SELECT * FROM demo.O WHERE L = @login AND T >= @since"
                    ]
            }

            test "a parameter is found without case, and not as a part of another name" {
                Queries.problems Queries.admissions "WHERE Hn = @HN"
                |> Expect.isEmpty "upper case"

                [ "Hn = @hn2"; "Hn = @@hn"; "Hn = x@hn"; "Hn = 'hn'" ]
                |> List.map (Queries.problems Queries.admissions)
                |> List.distinct
                |> Expect.equal "missed" [ [ "the parameter @hn is missing" ] ]
            }

            test "a parameter in a string or a comment does not count" {
                [
                    "SELECT '@hn'"
                    "SELECT 'it''s @hn'"
                    "SELECT 1 -- @hn"
                    "SELECT 1 /* Hn = \n @hn */"
                    "SELECT * FROM A /* WHERE /* number */ Hn = @hn */"
                ]
                |> List.map (Queries.problems Queries.admissions)
                |> List.distinct
                |> Expect.equal "missed" [ [ "the parameter @hn is missing" ] ]

                "/* a */ -- it's\nWHERE A = '--' AND Hn = @hn AND B = 'c' /* d */"
                |> Queries.problems Queries.admissions
                |> Expect.isEmpty "a parameter between strings and comments"
            }

            test "a placeholder in a comment does not count" {
                "SELECT * FROM S WHERE Hn = @hn AND N IN ({numberIds}) AND D IN ({dateIds}) -- {textIds} {other}"
                |> Queries.problems Queries.signals
                |> Expect.equal "the placeholders" [ "the placeholder {textIds} is missing" ]
            }

            test "a missing placeholder and a placeholder the code does not fill in are problems, the schema is not" {
                "SELECT * FROM {schema}.S WHERE Hn = @hn AND N IN ({numberIds}) AND D IN ({dateIds}) AND X = {other}"
                |> Queries.problems Queries.signals
                |> Expect.equal
                    "the placeholders"
                    [ "the placeholder {textIds} is missing"; "the placeholder {other} is unknown" ]
            }

            test "every parameter of a query must be there" {
                "SELECT * FROM {schema}.O WHERE L = @login"
                |> Queries.problems Queries.activePatient
                |> Expect.equal
                    "the parameters"
                    [ "the parameter @domainLogin is missing"; "the parameter @since is missing" ]
            }

            test "the columns a query misses are found without case" {
                [ "login"; "HOSPITALNUMBER" ]
                |> Queries.missingColumns Queries.activePatient
                |> Expect.isEmpty "all there"

                [ "Login"; "Hospital" ]
                |> Queries.missingColumns Queries.activePatient
                |> Expect.equal "the missing column" [ "HospitalNumber" ]
            }
        ]
