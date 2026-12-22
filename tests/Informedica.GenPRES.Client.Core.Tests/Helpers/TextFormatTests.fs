namespace Informedica.GenPRES.Client.Core.Tests.Helpers


/// The local date and time of a moment, and the break points a value of the order plan gets after its slashes.
module TextFormatTests =

    open Informedica.GenPRES.Client.Core.Helpers

    open System
    open Expecto
    open Expecto.Flip


    [<Tests>]
    let tests =
        testList
            "TextFormat"
            [
                test "a moment is written with the local date and time" {
                    DateTime(2026, 2, 3, 4, 5, 0, DateTimeKind.Local).ToUniversalTime()
                    |> TextFormat.dateTime
                    |> Expect.equal "day before month" "03-02-2026 04:05"
                }

                testList
                    "breakAfterSlash"
                    [
                        test "a unit gets a break point after each slash" {
                            "0,053 - 0,5 microg/kg/min"
                            |> TextFormat.breakAfterSlash
                            |> Expect.equal "after microg and kg" "0,053 - 0,5 microg/\u200Bkg/\u200Bmin"
                        }

                        test "the values of several items get a break point after each slash" {
                            "76/380/95/1,25 mg"
                            |> TextFormat.breakAfterSlash
                            |> Expect.equal "after 76, 380 and 95" "76/\u200B380/\u200B95/\u200B1,25 mg"
                        }

                        test "a value without a slash is unchanged" {
                            "17,5 mL" |> TextFormat.breakAfterSlash |> Expect.equal "unchanged" "17,5 mL"
                        }

                        test "an empty value stays empty" {
                            "" |> TextFormat.breakAfterSlash |> Expect.equal "empty" ""
                        }
                    ]
            ]
