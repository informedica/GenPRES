module Informedica.GenPRES.Client.Core.Tests.StateMachines.CarryOverMachineTests

open Informedica.GenPRES.Client.Core.StateMachines
open Expecto
open Expecto.Flip
open CarryOverMachine
open Informedica.GenPRES.Client.Core.Tests.OrderFixtures


let owner =
    {
        UserId = "u"
        PatientId = "p"
    }
let otherPatient = { owner with PatientId = "q" }
let otherUser = { owner with UserId = "v" }

/// The order plan of a tab as it opened, with nothing unsigned.
let unchanged =
    {
        Unchanged = true
        Unsigned = None
        RequestOut = false
    }

/// The order plan of a tab with two unsigned orders.
let holding =
    {
        Unchanged = false
        Unsigned = Some(two.OrderContexts, [||])
        RequestOut = false
    }

/// The order plan of a tab that the user changed, with nothing to hand over.
let changedEmpty =
    {
        Unchanged = false
        Unsigned = None
        RequestOut = false
    }

/// The order plan of a tab with two unsigned orders and a request out.
let busy = { holding with RequestOut = true }

let run plan msgs state =
    msgs
    |> List.fold (fun (state, _) msg -> CarryOverState.transition plan msg state) (state, [])

/// A tab started with the id and opened for the owner.
let tabOf id who plan =
    CarryOverState.initial
    |> run plan [ CarryOverMsg.Started id; CarryOverMsg.OwnerOpened who ]
    |> fst

let received m = CarryOverMsg.Received m


[<Tests>]
let tests =
    testList
        "CarryOverState.transition"
        [
            test "a tab that opens for a user and a patient asks once; the same owner again asks nothing" {
                let started, _ = CarryOverState.transition unchanged (CarryOverMsg.Started "new") CarryOverState.initial

                let asked, effects = CarryOverState.transition unchanged (CarryOverMsg.OwnerOpened owner) started

                effects
                |> Expect.equal "asks" [ CarryOverEffect.Post(TabMessage.Asking("new", owner)) ]

                CarryOverState.transition unchanged (CarryOverMsg.OwnerOpened owner) asked
                |> Expect.equal "renewed, nothing" (asked, [])
            }

            test "a tab that has not started neither asks nor answers" {
                CarryOverState.transition unchanged (CarryOverMsg.OwnerOpened owner) CarryOverState.initial
                |> Expect.equal "no ask" (CarryOverState.initial, [])

                CarryOverState.transition holding (received (TabMessage.Asking("new", owner))) CarryOverState.initial
                |> Expect.equal "no answer" (CarryOverState.initial, [])
            }

            test "an old tab with unsigned orders for the owner answers with their number and checks its Session" {
                tabOf "old" owner holding
                |> CarryOverState.transition holding (received (TabMessage.Asking("new", owner)))
                |> snd
                |> Expect.equal
                    "holding two"
                    [
                        CarryOverEffect.Post(TabMessage.Holding("old", "new", owner, 2))
                        CarryOverEffect.CheckSession
                    ]
            }

            test "no answer for another patient, another user, nothing unsigned, or its own question" {
                let old = tabOf "old" owner holding

                for who in [ otherPatient; otherUser ] do
                    old
                    |> CarryOverState.transition holding (received (TabMessage.Asking("new", who)))
                    |> Expect.equal $"%A{who}" (old, [])

                let empty = tabOf "old" owner changedEmpty

                empty
                |> CarryOverState.transition changedEmpty (received (TabMessage.Asking("new", owner)))
                |> Expect.equal
                    "nothing unsigned: only the check of its Session"
                    (empty, [ CarryOverEffect.CheckSession ])

                old
                |> CarryOverState.transition holding (received (TabMessage.Asking("old", owner)))
                |> Expect.equal "itself" (old, [])
            }

            test "the new tab offers the first holder only, and only while its order plan is unchanged" {
                let fresh = tabOf "new" owner unchanged

                let offered, _ =
                    fresh
                    |> run
                        unchanged
                        [
                            received (TabMessage.Holding("old-1", "new", owner, 2))
                            received (TabMessage.Holding("old-2", "new", owner, 5))
                        ]

                offered |> CarryOverState.offer |> Expect.equal "the first" (Some 2)

                let early =
                    fresh
                    |> CarryOverState.transition changedEmpty (received (TabMessage.Holding("old-1", "new", owner, 2)))
                    |> fst

                early
                |> CarryOverState.offerShown changedEmpty
                |> Expect.isNone "kept but not shown while the order plan is not as it opened"

                early
                |> CarryOverState.offerShown unchanged
                |> Expect.equal "shown once the order plan is as it opened" (Some 2)

                fresh
                |> CarryOverState.transition unchanged (received (TabMessage.Holding("old-1", "other", owner, 2)))
                |> fst
                |> CarryOverState.offer
                |> Expect.isNone "for another asker"

                // the answer to a question for an earlier patient arrives after the tab opened for another
                let moved, _ =
                    fresh
                    |> CarryOverState.transition unchanged (CarryOverMsg.OwnerOpened otherPatient)

                moved
                |> CarryOverState.transition unchanged (received (TabMessage.Holding("old-1", "new", owner, 2)))
                |> fst
                |> CarryOverState.offer
                |> Expect.isNone "for another patient"
            }

            test "accepting asks the holder; a plan changed since the offer drops it; dismiss drops it" {
                let offered =
                    tabOf "new" owner unchanged
                    |> run unchanged [ received (TabMessage.Holding("old", "new", owner, 2)) ]
                    |> fst

                offered
                |> CarryOverState.transition unchanged CarryOverMsg.Accept
                |> snd
                |> Expect.equal "requests" [ CarryOverEffect.Post(TabMessage.Requesting("new", "old")) ]

                offered
                |> run unchanged [ CarryOverMsg.Accept; received (TabMessage.Holding("old-2", "new", owner, 5)) ]
                |> fst
                |> CarryOverState.offer
                |> Expect.isNone "a holder that answers after the accept is not offered"

                let dropped, effects = offered |> CarryOverState.transition changedEmpty CarryOverMsg.Accept
                (dropped |> CarryOverState.offer, effects)
                |> Expect.equal "changed since" (None, [])

                offered
                |> CarryOverState.transition unchanged CarryOverMsg.Dismiss
                |> fst
                |> CarryOverState.offer
                |> Expect.isNone "dismissed"
            }

            test "the holder hands over once, to an asker it answered, and keeps its orders until they opened" {
                let answered =
                    tabOf "old" owner holding
                    |> run holding [ received (TabMessage.Asking("new", owner)) ]
                    |> fst

                let handed, effects =
                    answered
                    |> CarryOverState.transition holding (received (TabMessage.Requesting("new", "old")))

                effects
                |> Expect.equal
                    "the orders, no clear yet"
                    [
                        CarryOverEffect.Post(TabMessage.Handover("new", owner, two.OrderContexts, [||]))
                    ]

                handed
                |> CarryOverState.transition holding (received (TabMessage.Requesting("new", "old")))
                |> snd
                |> Expect.isEmpty "a second request gets nothing"

                answered
                |> CarryOverState.transition holding (received (TabMessage.Requesting("stranger", "old")))
                |> snd
                |> Expect.isEmpty "an asker it did not answer gets nothing"

                answered
                |> CarryOverState.transition holding (received (TabMessage.Requesting("new", "other")))
                |> snd
                |> Expect.isEmpty "a request to another holder gets nothing"

                handed
                |> CarryOverState.transition holding (received (TabMessage.Opened("stranger", "old")))
                |> snd
                |> Expect.isEmpty "an opened from another asker clears nothing"

                handed
                |> CarryOverState.transition holding (received (TabMessage.Opened("new", "other")))
                |> snd
                |> Expect.isEmpty "an opened to another holder clears nothing"

                let cleared, effects =
                    handed
                    |> CarryOverState.transition holding (received (TabMessage.Opened("new", "old")))

                effects |> Expect.equal "clears once opened" [ CarryOverEffect.ClearPlan ]

                cleared
                |> CarryOverState.transition holding (received (TabMessage.Opened("new", "old")))
                |> snd
                |> Expect.isEmpty "clears once"

                handed
                |> run
                    holding
                    [
                        CarryOverMsg.OwnerOpened otherPatient
                        received (TabMessage.Opened("new", "old"))
                    ]
                |> snd
                |> Expect.isEmpty "a tab opened for another patient keeps its order plan"
            }

            test "the holder declines a request while busy or after giving its orders to another tab" {
                let answered =
                    tabOf "old" owner holding
                    |> run
                        holding
                        [
                            received (TabMessage.Asking("new", owner))
                            received (TabMessage.Asking("other", owner))
                        ]
                    |> fst

                tabOf "old" owner busy
                |> CarryOverState.transition busy (received (TabMessage.Asking("new", owner)))
                |> snd
                |> Expect.equal
                    "busy: still answers, so the offer comes back after a decline"
                    [
                        CarryOverEffect.Post(TabMessage.Holding("old", "new", owner, 2))
                        CarryOverEffect.CheckSession
                    ]

                answered
                |> CarryOverState.transition busy (received (TabMessage.Requesting("new", "old")))
                |> snd
                |> Expect.equal "busy: declines" [ CarryOverEffect.Post(TabMessage.Declined("new", "old")) ]

                let handed, _ =
                    answered
                    |> CarryOverState.transition holding (received (TabMessage.Requesting("new", "old")))

                handed
                |> CarryOverState.transition holding (received (TabMessage.Requesting("other", "old")))
                |> snd
                |> Expect.equal
                    "given to another tab: declines"
                    [ CarryOverEffect.Post(TabMessage.Declined("other", "old")) ]

                handed
                |> run
                    holding
                    [
                        received (TabMessage.Asking("third", owner))
                        received (TabMessage.Requesting("other", "old"))
                    ]
                |> snd
                |> Expect.equal
                    "a question from a third tab does not free the orders"
                    [ CarryOverEffect.Post(TabMessage.Declined("other", "old")) ]

                // the tab it gave the orders to failed to open them and asks again
                handed
                |> run
                    holding
                    [
                        received (TabMessage.Asking("new", owner))
                        received (TabMessage.Requesting("other", "old"))
                    ]
                |> snd
                |> Expect.equal
                    "free again after the asker asks again"
                    [
                        CarryOverEffect.Post(TabMessage.Handover("other", owner, two.OrderContexts, [||]))
                    ]
            }

            test "a declined tab stops waiting and asks again; a decline from another holder changes nothing" {
                let requested =
                    tabOf "new" owner unchanged
                    |> run unchanged [ received (TabMessage.Holding("old", "new", owner, 2)); CarryOverMsg.Accept ]
                    |> fst

                let declined, effects =
                    requested
                    |> CarryOverState.transition unchanged (received (TabMessage.Declined("new", "old")))

                effects
                |> Expect.equal "asks again" [ CarryOverEffect.Post(TabMessage.Asking("new", owner)) ]

                declined
                |> CarryOverState.transition unchanged (received (TabMessage.Holding("old", "new", owner, 2)))
                |> fst
                |> CarryOverState.offer
                |> Expect.equal "offers again" (Some 2)

                requested
                |> CarryOverState.transition unchanged (received (TabMessage.Declined("new", "stranger")))
                |> Expect.equal "another holder" (requested, [])

                requested
                |> CarryOverState.transition unchanged (received (TabMessage.Declined("other", "old")))
                |> Expect.equal "another asker" (requested, [])
            }

            test "the new tab opens the orders only after its own request, and only for its own user and patient" {
                let handover who =
                    received (TabMessage.Handover("new", who, two.OrderContexts, [||]))

                let handoverTo asker =
                    received (TabMessage.Handover(asker, owner, two.OrderContexts, [||]))

                let requested =
                    tabOf "new" owner unchanged
                    |> run unchanged [ received (TabMessage.Holding("old", "new", owner, 2)); CarryOverMsg.Accept ]
                    |> fst

                requested
                |> CarryOverState.transition unchanged (handover owner)
                |> snd
                |> Expect.equal "opens" [ CarryOverEffect.OpenCarried(two.OrderContexts, [||]) ]

                requested
                |> CarryOverState.transition unchanged (handover otherPatient)
                |> Expect.equal "another patient: nothing" (requested, [])

                requested
                |> CarryOverState.transition unchanged (handoverTo "other")
                |> Expect.equal "another asker: nothing" (requested, [])

                let notAsked = tabOf "new" owner unchanged

                notAsked
                |> CarryOverState.transition unchanged (handover owner)
                |> Expect.equal "not asked: nothing" (notAsked, [])
            }

            test "a new tab whose order plan was emptied during the open forgets its owner, so it asks again" {
                let opening =
                    tabOf "new" owner unchanged
                    |> run
                        unchanged
                        [
                            received (TabMessage.Holding("old", "new", owner, 2))
                            CarryOverMsg.Accept
                            received (TabMessage.Handover("new", owner, two.OrderContexts, [||]))
                        ]
                    |> fst

                let dropped, effects = opening |> CarryOverState.transition unchanged CarryOverMsg.CarriedDropped

                effects |> Expect.isEmpty "asks nothing yet"

                dropped
                |> CarryOverState.transition unchanged (CarryOverMsg.OwnerOpened owner)
                |> snd
                |> Expect.equal "the same owner asks again" [ CarryOverEffect.Post(TabMessage.Asking("new", owner)) ]

                let idle = tabOf "new" owner unchanged

                idle
                |> CarryOverState.transition unchanged CarryOverMsg.CarriedDropped
                |> Expect.equal "not waiting: nothing" (idle, [])
            }

            test "the new tab tells the holder when the orders opened, and asks again when they did not" {
                let opening =
                    tabOf "new" owner unchanged
                    |> run
                        unchanged
                        [
                            received (TabMessage.Holding("old", "new", owner, 2))
                            CarryOverMsg.Accept
                            received (TabMessage.Handover("new", owner, two.OrderContexts, [||]))
                        ]
                    |> fst

                let opened, effects = opening |> CarryOverState.transition unchanged CarryOverMsg.CarriedOpened

                effects
                |> Expect.equal "tells the holder" [ CarryOverEffect.Post(TabMessage.Opened("new", "old")) ]

                opened
                |> CarryOverState.transition unchanged CarryOverMsg.CarriedOpened
                |> snd
                |> Expect.isEmpty "tells once"

                opening
                |> CarryOverState.transition unchanged CarryOverMsg.CarriedNotOpened
                |> snd
                |> Expect.equal "asks again" [ CarryOverEffect.Post(TabMessage.Asking("new", owner)) ]
            }

            test "a tab that closes before the orders it was given opened frees them for the next tab" {
                let handed =
                    tabOf "old" owner holding
                    |> run
                        holding
                        [
                            received (TabMessage.Asking("new", owner))
                            received (TabMessage.Asking("other", owner))
                            received (TabMessage.Requesting("new", "old"))
                        ]
                    |> fst

                handed
                |> run
                    holding
                    [
                        received (TabMessage.Closed "third")
                        received (TabMessage.Requesting("other", "old"))
                    ]
                |> snd
                |> Expect.equal
                    "another tab that closes does not free the orders"
                    [ CarryOverEffect.Post(TabMessage.Declined("other", "old")) ]

                handed
                |> run
                    holding
                    [
                        received (TabMessage.Closed "new")
                        received (TabMessage.Requesting("other", "old"))
                    ]
                |> snd
                |> Expect.equal
                    "the closed tab frees them"
                    [
                        CarryOverEffect.Post(TabMessage.Handover("other", owner, two.OrderContexts, [||]))
                    ]
            }

            test "a new tab drops the offer of a holder that closes, and asks again when it waited for its orders" {
                let offered =
                    tabOf "new" owner unchanged
                    |> run unchanged [ received (TabMessage.Holding("old", "new", owner, 2)) ]
                    |> fst

                offered
                |> run unchanged [ received (TabMessage.Closed "other") ]
                |> fst
                |> CarryOverState.offer
                |> Expect.equal "another tab that closes keeps the offer" (Some 2)

                offered
                |> run unchanged [ received (TabMessage.Closed "old") ]
                |> fst
                |> CarryOverState.offer
                |> Expect.isNone "the offer of the closed holder is gone"

                offered
                |> run unchanged [ CarryOverMsg.Accept; received (TabMessage.Closed "other") ]
                |> snd
                |> Expect.isEmpty "keeps waiting for its holder"

                let asked, effects =
                    offered
                    |> run unchanged [ CarryOverMsg.Accept; received (TabMessage.Closed "old") ]

                effects
                |> Expect.equal "asks again" [ CarryOverEffect.Post(TabMessage.Asking("new", owner)) ]

                asked
                |> run unchanged [ received (TabMessage.Holding("third", "new", owner, 3)) ]
                |> fst
                |> CarryOverState.offer
                |> Expect.equal "another holder can answer" (Some 3)
            }

            test "a Session that ends makes the tab forget its offer and its owner, so the same owner asks again" {
                let offered =
                    tabOf "new" owner unchanged
                    |> run unchanged [ received (TabMessage.Holding("old", "new", owner, 2)) ]
                    |> fst

                let closed, effects = offered |> CarryOverState.transition unchanged CarryOverMsg.OwnerClosed

                effects |> Expect.isEmpty "nothing posted"
                closed |> CarryOverState.offer |> Expect.isNone "the offer is gone"

                closed
                |> CarryOverState.transition unchanged (CarryOverMsg.OwnerOpened owner)
                |> snd
                |> Expect.equal "asks again" [ CarryOverEffect.Post(TabMessage.Asking("new", owner)) ]
            }

            test "a holder whose Session ended does not clear its order plan on a late message that the orders opened" {
                let handed =
                    tabOf "old" owner holding
                    |> run
                        holding
                        [
                            received (TabMessage.Asking("new", owner))
                            received (TabMessage.Requesting("new", "old"))
                        ]
                    |> fst

                handed
                |> CarryOverState.transition holding (received (TabMessage.Opened("new", "old")))
                |> snd
                |> Expect.equal "before the ending: clears" [ CarryOverEffect.ClearPlan ]

                handed
                |> run unchanged [ CarryOverMsg.OwnerClosed; received (TabMessage.Opened("new", "old")) ]
                |> snd
                |> Expect.isEmpty "after the ending: the order plan of the next patient stays"
            }

            test "the message of a closing tab names the tab; a tab that has not started has none" {
                tabOf "new" owner unchanged
                |> CarryOverState.closedMessage
                |> Expect.equal "names the tab" (Some(TabMessage.Closed "new"))

                CarryOverState.initial |> CarryOverState.closedMessage |> Expect.isNone "none"
            }
        ]
