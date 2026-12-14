/// The notice policy of an order scenario, linked in from the client project.
module Informedica.GenPRES.Client.Core.Tests.Policies.ScenarioNoticePolicyTests

open Informedica.GenPRES.Client.Core.Models
open Informedica.GenPRES.Client.Core.Policies
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Client.Core.Tests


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
        ]
