module Informedica.GenPRES.Client.Core.Tests.Models.TotalNormTests

open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Client.Core.Models
open Informedica.GenPRES.Client.Core.Tests.OrderFixtures


[<Tests>]
let tests =
    testList
        "TotalNorm"
        [
            testList
                "isValid"
                [
                    for name, n, expected in
                        [
                            "both bounds", totalNorm "volume" (Some 60m) (Some 80m), true
                            "equal bounds", totalNorm "volume" (Some 60m) (Some 60m), true
                            "only a minimum", totalNorm "volume" (Some 60m) None, true
                            "only a maximum", totalNorm "volume" None (Some 80m), true
                            "no bound", totalNorm "volume" None None, true
                            "bounds of 0", totalNorm "volume" (Some 0m) (Some 0m), true
                            "a negative minimum", totalNorm "volume" (Some -1m) None, false
                            "a negative maximum", totalNorm "volume" None (Some -1m), false
                            "a minimum above the maximum", totalNorm "volume" (Some 81m) (Some 80m), false
                        ] do
                        test $"a norm with %s{name} is valid: %b{expected}" {
                            n |> TotalNorm.isValid |> Expect.equal name expected
                        }
                ]

            test "set adds a norm for a total without a norm" {
                [| energy |]
                |> TotalNorm.set volume
                |> Expect.equal "both norms" [| volume; energy |]
            }

            test "set replaces the norm with the same name" {
                [| volume; energy |]
                |> TotalNorm.set (totalNorm "volume" None (Some 70m))
                |> Expect.equal "the new volume norm" [| totalNorm "volume" None (Some 70m); energy |]
            }

            test "remove takes away the norm with the name" {
                [| volume; energy |]
                |> TotalNorm.remove "volume"
                |> Expect.equal "only energy" [| energy |]
            }

            test "remove of a name without a norm changes nothing" {
                [| energy |]
                |> TotalNorm.remove "volume"
                |> Expect.equal "unchanged" [| energy |]
            }

            test "isSet tells whether the norms hold a norm with the name" {
                [| volume |] |> TotalNorm.isSet "volume" |> Expect.isTrue "volume is set"
                [| volume |] |> TotalNorm.isSet "energie" |> Expect.isFalse "energy is not set"
            }
        ]
