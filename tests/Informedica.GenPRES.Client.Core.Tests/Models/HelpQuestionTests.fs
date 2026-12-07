module Informedica.GenPRES.Client.Core.Tests.Models.HelpQuestionTests

open Expecto
open Expecto.Flip
open Informedica.GenPRES.Client.Core.Models


let pin =
    HelpQuestion.create HelpCategory.Account "How do I change my PIN code?" "Choose Settings and then PIN code."

let rounding =
    HelpQuestion.create
        HelpCategory.Working
        "Why is the dose rounded?"
        "GenPRES rounds to the strengths the pharmacy has."

let error =
    HelpQuestion.create HelpCategory.Errors "What do I do with an error message?" "Call the service desk."

let questions = [ pin; rounding; error ]


[<Tests>]
let tests =
    testList
        "HelpQuestion"
        [
            testList
                "filter"
                [
                    test "an empty search keeps every question" {
                        questions |> HelpQuestion.filter "" None |> Expect.equal "all" questions
                    }

                    test "a blank search keeps every question" {
                        questions |> HelpQuestion.filter "   " None |> Expect.equal "all" questions
                    }

                    test "a match in the question" {
                        questions |> HelpQuestion.filter "PIN" None |> Expect.equal "pin" [ pin ]
                    }

                    test "a match in the answer" {
                        questions
                        |> HelpQuestion.filter "pharmacy" None
                        |> Expect.equal "rounding" [ rounding ]
                    }

                    test "the case of the search is ignored" {
                        questions
                        |> HelpQuestion.filter "SERVICE DESK" None
                        |> Expect.equal "error" [ error ]
                    }

                    test "the spaces around the search are ignored" {
                        questions
                        |> HelpQuestion.filter "  rounded  " None
                        |> Expect.equal "rounding" [ rounding ]
                    }

                    test "no match gives an empty list" {
                        questions |> HelpQuestion.filter "morphine" None |> Expect.isEmpty "none"
                    }

                    test "a category keeps only its questions" {
                        questions
                        |> HelpQuestion.filter "" (Some HelpCategory.Working)
                        |> Expect.equal "working" [ rounding ]
                    }

                    test "a category without questions gives an empty list" {
                        questions
                        |> HelpQuestion.filter "" (Some HelpCategory.Other)
                        |> Expect.isEmpty "none"
                    }

                    test "a category and a search together" {
                        questions
                        |> HelpQuestion.filter "the" (Some HelpCategory.Errors)
                        |> Expect.equal "error" [ error ]
                    }
                ]
        ]
