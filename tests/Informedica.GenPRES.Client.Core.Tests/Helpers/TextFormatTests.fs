namespace Informedica.GenPRES.Client.Core.Tests.Helpers


/// The break points a value of the order plan gets after its slashes.
module TextFormatTests =

    open Informedica.GenPRES.Client.Core.Helpers

    open Expecto
    open Expecto.Flip


    [<Tests>]
    let tests =
        testList
            "TextFormat"
            [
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
