/// A number in the language of the user.
module Informedica.GenPRES.Client.Core.Tests.Models.NumberTextTests

open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Localization
open Informedica.GenPRES.Client.Core.Models


[<Tests>]
let tests =
    testList
        "NumberText.ofDecimal"
        [
            test "English has a decimal point" { 6.9m |> NumberText.ofDecimal English 3 |> Expect.equal "6.9" "6.9" }

            for lang in [ Dutch; French; German; Spanish; Italian ] do
                test $"%A{lang} has a decimal comma" { 6.9m |> NumberText.ofDecimal lang 3 |> Expect.equal "6,9" "6,9" }

            test "every language has a narrow no-break space between the thousands" {
                [ English; Dutch; French; German; Spanish; Italian ]
                |> List.map (fun lang -> 12500.5m |> NumberText.ofDecimal lang 6)
                |> Expect.equal
                    "12 500.5 in English and 12 500,5 in the other languages"
                    [
                        "12\u202F500.5"
                        "12\u202F500,5"
                        "12\u202F500,5"
                        "12\u202F500,5"
                        "12\u202F500,5"
                        "12\u202F500,5"
                    ]
            }

            test "a number is rounded to the significant digits of the precision" {
                0.04166m |> NumberText.ofDecimal English 3 |> Expect.equal "0.0417" "0.0417"
            }

            test "a negative precision keeps every decimal" {
                1.23456789m
                |> NumberText.ofDecimal English -1
                |> Expect.equal "1.23456789" "1.23456789"
            }

            test "a whole number has no decimals" { 3m |> NumberText.ofDecimal English 3 |> Expect.equal "3" "3" }

            test "exact keeps every decimal in the language" {
                1.23456789m |> NumberText.exact Dutch |> Expect.equal "1,23456789" "1,23456789"
            }
        ]
