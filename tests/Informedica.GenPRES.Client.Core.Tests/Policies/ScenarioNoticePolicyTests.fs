/// The notice policy of an order scenario, linked in from the client project.
module Informedica.GenPRES.Client.Core.Tests.Policies.ScenarioNoticePolicyTests

open Informedica.GenPRES.Client.Core.Models
open Informedica.GenPRES.Client.Core.Policies
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Client.Core.Tests
open Informedica.GenPRES.Client.Core.Tests.OrderFixtures.PreparationFixtures


/// A translator that shows which term was asked for, so a test can assert terms, not prose.
let named (term: Terms) = $"<{term}>"


/// A scenario with one prescription line and the notices given.
let scenario notices =
    { OrderFixtures.scenario "o-1" "paracetamol" with
        Prescription = [| [| Valid [| Normal "paracetamol 240 mg" |] |] |]
        Notices = notices
    }


[<Tests>]
let tests =
    testList
        "ScenarioNoticePolicy"
        [
            test "a scenario without notices has none" {
                scenario [] |> ScenarioNoticePolicy.notices named |> Expect.isEmpty "no notices"
            }

            test "each notice is a translated warning, and no preparation a caution" {
                [
                    ScenarioNotice.NotRecalculated
                    ScenarioNotice.RulesNoLongerApply
                    ScenarioNotice.DoseChangedToFitTime
                    ScenarioNotice.NotPreparable
                    ScenarioNotice.NoPreparation
                ]
                |> scenario
                |> ScenarioNoticePolicy.notices named
                |> Expect.equal
                    "in the sequence of the list"
                    [|
                        Warning [| Normal(named Terms.``Prescribe Notice Not recalculated``) |]
                        Warning [| Normal(named Terms.``Prescribe Notice Rules no longer apply``) |]
                        Warning [| Normal(named Terms.``Prescribe Notice Dose changed to fit time``) |]
                        Warning [| Normal(named Terms.``Prescribe Notice Not preparable``) |]
                        Caution [| Normal(named Terms.``Prescribe Notice No preparation``) |]
                    |]
            }

            test "the notices come below the prescription, one per line" {
                [ ScenarioNotice.RulesNoLongerApply; ScenarioNotice.NoPreparation ]
                |> scenario
                |> ScenarioNoticePolicy.prescription named
                |> Expect.equal
                    "the line, then the notices"
                    [|
                        [| Valid [| Normal "paracetamol 240 mg" |] |]
                        [|
                            Warning [| Normal(named Terms.``Prescribe Notice Rules no longer apply``) |]
                        |]
                        [| Caution [| Normal(named Terms.``Prescribe Notice No preparation``) |] |]
                    |]
            }

            test "the notice asks to choose the preparation once the dose quantity has a single value" {
                order [ (several, [ item solved ]) ]
                |> withDoseQuantity solved
                |> ScenarioNoticePolicy.preparationNotice
                |> Expect.equal "the notice" (Some Terms.``Prescribe Notice Choose preparation``)
            }

            test "no notice about the preparation while the dose quantity has several values" {
                order [ (several, [ item solved ]) ]
                |> withDoseQuantity several
                |> ScenarioNoticePolicy.preparationNotice
                |> Expect.isNone "no notice"
            }

            test "no notice about the preparation once the preparation is solved" {
                order [ (solved, [ item solved ]) ]
                |> withDoseQuantity solved
                |> ScenarioNoticePolicy.preparationNotice
                |> Expect.isNone "no notice"
            }

            test "no notice about the preparation while the dose rate of an item is a range" {
                order [ (several, [ item solved |> withItemRate withMaximum ]) ]
                |> continuous
                |> withDoseQuantity solved
                |> ScenarioNoticePolicy.preparationNotice
                |> Expect.isNone "no notice"
            }

            test "the notice asks to choose the preparation once the dose rate of every item is chosen" {
                order [ (several, [ item several |> withItemRate solved ]) ]
                |> continuous
                |> withDoseQuantity solved
                |> ScenarioNoticePolicy.preparationNotice
                |> Expect.equal "the notice" (Some Terms.``Prescribe Notice Choose preparation``)
            }

            test "the notice asks to choose the preparation of a timed order while the dose rate of an item is a range" {
                order [ (several, [ item several |> withItemRate withMaximum ]) ]
                |> timed
                |> withDoseQuantity solved
                |> ScenarioNoticePolicy.preparationNotice
                |> Expect.equal "the notice" (Some Terms.``Prescribe Notice Choose preparation``)
            }
        ]
