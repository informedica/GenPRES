namespace Informedica.GenPRES.Client.Core.Tests.MachinePolicies


/// What the hand-over machine reads of the order plan and the Session of its own tab.
module CarryOverPolicyTests =

    open Informedica.GenPRES.Client.Core.Policies
    open Informedica.GenPRES.Client.Core.StateMachines
    open Informedica.GenPRES.Client.Core.MachinePolicies
    open Informedica.GenPRES.Client.Core.Tests.StateMachines

    open Expecto
    open Expecto.Flip
    open Informedica.GenPRES.Shared.Api
    open PlanWorkPolicy
    open CarryOverMachine
    open OrderPlanMachine
    open SessionMachine
    open Informedica.GenPRES.Client.Core.Tests.OrderFixtures
    open OrderPlanFixtures


    [<Tests>]
    let tests =
        testList
            "CarryOverPolicy"
            [
                test "an order plan as it opened is unchanged and holds nothing to hand over" {
                    shown
                    |> CarryOverPolicy.planHolding
                    |> Expect.equal
                        "unchanged"
                        {
                            Unchanged = true
                            Unsigned = None
                            RequestOut = false
                        }
                }

                test "an order plan with unsigned orders hands over its orders and norms" {
                    settled two None
                    |> OrderPlanState.withWork PlanWork.Changed
                    |> CarryOverPolicy.planHolding
                    |> Expect.equal
                        "the unsigned orders"
                        {
                            Unchanged = false
                            Unsigned = Some(two.OrderContexts, two.Norms)
                            RequestOut = false
                        }
                }

                test "a changed order plan without orders has nothing to hand over" {
                    settled (plan [||]) None
                    |> OrderPlanState.withWork PlanWork.Changed
                    |> CarryOverPolicy.planHolding
                    |> _.Unsigned
                    |> Expect.isNone "every order removed"
                }

                test "an order plan with a request out tells its orders and that a request is out" {
                    recalculating two None "r-1" (OrderPlanCommand.FilterRows([||], two))
                    |> OrderPlanState.withWork PlanWork.Changed
                    |> CarryOverPolicy.planHolding
                    |> Expect.equal
                        "a request out"
                        {
                            Unchanged = false
                            Unsigned = Some(two.OrderContexts, two.Norms)
                            RequestOut = true
                        }
                }

                test "an order plan that opens carried orders has a request out" {
                    shown
                    |> OrderPlanState.transition (OrderPlanMsg.OpenCarried(two.OrderContexts, [||], "r-2"))
                    |> fst
                    |> CarryOverPolicy.planHolding
                    |> _.RequestOut
                    |> Expect.isTrue "the order plan as it opened still shows"
                }

                test "an order plan with a request out or without patient data is not unchanged" {
                    recalculating one None "r-1" (OrderPlanCommand.Open(patient, one.OrderContexts, [||]))
                    |> CarryOverPolicy.planHolding
                    |> _.Unchanged
                    |> Expect.isFalse "a request out"

                    OrderPlanState.noPatientData
                    |> CarryOverPolicy.planHolding
                    |> Expect.equal
                        "no patient data"
                        {
                            Unchanged = false
                            Unsigned = None
                            RequestOut = false
                        }
                }

                test "the owner is the user and the patient of an open Session" {
                    SessionState.opened SessionMachineTests.full None
                    |> SessionState.view
                    |> CarryOverPolicy.ownerOf
                    |> Expect.equal
                        "user and patient"
                        (Some
                            {
                                UserId = "u"
                                PatientId = "p"
                            })
                }

                test "a Session that closes keeps its owner until the close ended" {
                    SessionView.Closing SessionMachineTests.full
                    |> CarryOverPolicy.ownerOf
                    |> Expect.equal
                        "user and patient"
                        (Some
                            {
                                UserId = "u"
                                PatientId = "p"
                            })
                }

                test "no owner for an anonymous Session or an open Session without a patient" {
                    SessionView.Anonymous |> CarryOverPolicy.ownerOf |> Expect.isNone "anonymous"

                    SessionState.opened (SessionMachineTests.sessionWith None None) None
                    |> SessionState.view
                    |> CarryOverPolicy.ownerOf
                    |> Expect.isNone "no patient"
                }
            ]
