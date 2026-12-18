namespace Informedica.GenPRES.Client.Core.Tests.Policies


/// The fold of the preparation: folded until the dose and the administration are solved and a preparation value is
/// still to pick, the user's toggle in between, and a server answer that changes the outcome of the rule dropping the
/// toggle. Also the variables of the dosing, administration and preparation sections that the rule reads.
module SectionFoldPolicyTests =

    open Informedica.GenPRES.Client.Core.Policies

    open Expecto
    open Expecto.Flip
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models
    open Informedica.GenPRES.Client.Core.Tests


    let vu vals =
        Order.ValueUnit.create (vals |> Array.map (fun v -> (string v, v))) "mg" "mass" true "nl" ""


    let variable vals =
        Order.Variable.create "test" false None false None None false (vals |> Option.map vu)


    let ovar vals =
        let var = variable vals
        Order.OrderVariable.create "test" (variable None) (variable None) var None IsNormal


    let oneVal = ovar (Some [| 5m |])
    let twoVals = ovar (Some [| 5m; 10m |])
    let noVals = ovar None


    /// A variable without values, with a range from 1 to 4.
    let range =
        let var = Order.Variable.create "test" false (Some(vu [| 1m |])) true None (Some(vu [| 4m |])) true None

        Order.OrderVariable.create "test" (variable None) (variable None) var None IsNormal


    let emptyOrder = OrderFixtures.defaultFor<Order>()


    /// A dose with every variable v.
    let dose v =
        {
            Quantity = v
            PerTime = v
            Rate = v
            Total = v
            QuantityAdjust = v
            PerTimeAdjust = v
            RateAdjust = v
            TotalAdjust = v
        }


    /// An item named name with every dose, quantity and concentration variable v.
    let item name additional v =
        { OrderFixtures.defaultFor<Item>() with
            Name = name
            IsAdditional = additional
            Dose = dose v
            OrderableQuantity = v
            OrderableConcentration = v
            ComponentConcentration = v
        }


    let discontinuous = { emptyOrder.Schedule with IsDiscontinuous = true }
    let continuous = { emptyOrder.Schedule with IsContinuous = true }
    let timed = { emptyOrder.Schedule with IsTimed = true }
    let once = { emptyOrder.Schedule with IsOnce = true }


    let comp name items =
        { OrderFixtures.defaultFor<Component>() with
            Name = name
            Items = items
        }


    /// An order with the schedule sch, every dose, frequency, time and orderable quantity variable v, and the
    /// components.
    let orderWith sch v comps =
        { emptyOrder with
            Schedule =
                { sch with
                    Frequency = v
                    Time = v
                }
            Orderable =
                { emptyOrder.Orderable with
                    Dose = dose v
                    OrderableQuantity = v
                    Components = comps
                }
        }


    /// An order with the schedule sch, every variable v, and one component of the items.
    let order sch v items = orderWith sch v [| comp "cmp" items |]


    /// An order of two components, every variable a single value except the dose of the dosing item, which is
    /// doseVar, and the substance orderable concentration of the dosing item, which is prepConc.
    let twoComponents doseVar prepConc =
        let itm =
            { item "a" false oneVal with
                Dose = dose doseVar
                OrderableConcentration = prepConc
            }

        orderWith discontinuous oneVal [| comp "c1" [| itm |]; comp "c2" [| item "b" false oneVal |] |]


    /// The order of twoComponents with a preparation value still to pick, and the dose per time of the dosing item a
    /// range without values.
    let doseRange =
        let ord = twoComponents oneVal twoVals
        let cmp = ord.Orderable.Components[0]
        let itm = cmp.Items[0]
        let itm = { itm with Dose = { itm.Dose with PerTime = range } }

        { ord with
            Orderable =
                { ord.Orderable with Components = [| { cmp with Items = [| itm |] }; ord.Orderable.Components[1] |] }
        }


    [<Tests>]
    let tests =
        testList
            "SectionFoldPolicy"
            [
                testList
                    "allSolved"
                    [
                        test "every variable with one value is solved" {
                            [ oneVal; oneVal ]
                            |> SectionFoldPolicy.allSolved
                            |> Expect.isTrue "should be solved"
                        }

                        test "one variable with two values is not solved" {
                            [ oneVal; twoVals ]
                            |> SectionFoldPolicy.allSolved
                            |> Expect.isFalse "should not be solved"
                        }

                        test "one variable with no values is not solved" {
                            [ oneVal; noVals ]
                            |> SectionFoldPolicy.allSolved
                            |> Expect.isFalse "should not be solved"
                        }

                        test "an empty section counts as solved" {
                            [] |> SectionFoldPolicy.allSolved |> Expect.isTrue "should be solved"
                        }
                    ]

                testList
                    "selectedComponent"
                    [
                        let twoComps =
                            orderWith
                                discontinuous
                                oneVal
                                [|
                                    comp "c1" [| item "a" false oneVal |]
                                    comp "c2" [| item "b" false oneVal |]
                                |]

                        test "takes the named component" {
                            twoComps
                            |> SectionFoldPolicy.selectedComponent (Some "c2")
                            |> Option.map _.Name
                            |> Expect.equal "should be c2" (Some "c2")
                        }

                        test "takes the first component without a name" {
                            twoComps
                            |> SectionFoldPolicy.selectedComponent None
                            |> Option.map _.Name
                            |> Expect.equal "should be c1" (Some "c1")
                        }

                        test "is None for a name not found" {
                            twoComps
                            |> SectionFoldPolicy.selectedComponent (Some "q")
                            |> Expect.isNone "should be none"
                        }
                    ]

                testList
                    "dosingItem"
                    [
                        test "takes the named item" {
                            order discontinuous oneVal [| item "a" false oneVal; item "b" false oneVal |]
                            |> SectionFoldPolicy.dosingItem None (Some "b")
                            |> Option.map _.Name
                            |> Expect.equal "should be b" (Some "b")
                        }

                        test "takes the first item that is not additional without a name" {
                            order discontinuous oneVal [| item "x" true oneVal; item "a" false oneVal |]
                            |> SectionFoldPolicy.dosingItem None None
                            |> Option.map _.Name
                            |> Expect.equal "should be a" (Some "a")
                        }

                        test "takes the first item for a name not found" {
                            order discontinuous oneVal [| item "a" false oneVal |]
                            |> SectionFoldPolicy.dosingItem None (Some "q")
                            |> Option.map _.Name
                            |> Expect.equal "should be a" (Some "a")
                        }

                        test "takes the item of the named component" {
                            orderWith
                                discontinuous
                                oneVal
                                [|
                                    comp "c1" [| item "a" false oneVal |]
                                    comp "c2" [| item "b" false oneVal |]
                                |]
                            |> SectionFoldPolicy.dosingItem (Some "c2") None
                            |> Option.map _.Name
                            |> Expect.equal "should be b" (Some "b")
                        }

                        test "is None without components" {
                            emptyOrder
                            |> SectionFoldPolicy.dosingItem None None
                            |> Expect.isNone "should be none"
                        }
                    ]

                testList
                    "dosingVariables"
                    [
                        test "a dose per time with a range is shown" {
                            doseRange
                            |> SectionFoldPolicy.dosingVariables false None None
                            |> List.contains range
                            |> Expect.isTrue "should show the range"
                        }

                        test "a discontinuous order shows the dose quantity and the dose per time" {
                            let itm = item "a" false oneVal

                            order discontinuous oneVal [| itm |]
                            |> SectionFoldPolicy.dosingVariables false None (Some itm.Name)
                            |> List.length
                            |> Expect.equal "should be two" 2
                        }

                        test "a once order with an adjusted dose also shows the adjusted dose quantity" {
                            let itm = item "a" false oneVal

                            order once oneVal [| itm |]
                            |> SectionFoldPolicy.dosingVariables true None (Some itm.Name)
                            |> List.length
                            |> Expect.equal "should be three" 3
                        }

                        test "a continuous order shows the dose rate alone" {
                            let itm = item "a" false oneVal

                            order continuous oneVal [| itm |]
                            |> SectionFoldPolicy.dosingVariables false None (Some itm.Name)
                            |> List.length
                            |> Expect.equal "should be one" 1
                        }

                        test "a variable without values is not shown" {
                            let itm = item "a" false noVals

                            order discontinuous oneVal [| itm |]
                            |> SectionFoldPolicy.dosingVariables false None (Some itm.Name)
                            |> Expect.isEmpty "should be empty"
                        }

                        test "no item shows nothing" {
                            order discontinuous oneVal [||]
                            |> SectionFoldPolicy.dosingVariables false None None
                            |> Expect.isEmpty "should be empty"
                        }
                    ]

                testList
                    "administrationVariables"
                    [
                        test "a discontinuous order shows the frequency, the dose quantity and the time" {
                            order discontinuous oneVal [||]
                            |> SectionFoldPolicy.administrationVariables
                            |> List.length
                            |> Expect.equal "should be three" 3
                        }

                        test "a continuous order shows the dose rate also without values" {
                            order continuous noVals [||]
                            |> SectionFoldPolicy.administrationVariables
                            |> List.length
                            |> Expect.equal "should be one" 1
                        }

                        test "a frequency with a range is shown" {
                            let ord = order discontinuous oneVal [||]

                            { ord with Schedule = { ord.Schedule with Frequency = range } }
                            |> SectionFoldPolicy.administrationVariables
                            |> List.contains range
                            |> Expect.isTrue "should contain the frequency"
                        }

                        test "a timed order shows the frequency, the dose quantity, the dose rate and the time" {
                            order timed oneVal [||]
                            |> SectionFoldPolicy.administrationVariables
                            |> List.length
                            |> Expect.equal "should be four" 4
                        }
                    ]

                testList
                    "preparationVariables"
                    [
                        test "a single component shows no preparation variable without a component concentration" {
                            order discontinuous oneVal [| item "a" false oneVal |]
                            |> SectionFoldPolicy.preparationVariables None None
                            |> Expect.isEmpty "should be empty"
                        }

                        test "a single component shows a component concentration with more than one defined value" {
                            let conc =
                                Order.OrderVariable.create
                                    "test"
                                    (variable (Some [| 1m; 2m |]))
                                    (variable None)
                                    (variable (Some [| 1m |]))
                                    None
                                    IsNormal

                            let itm = { item "a" false oneVal with ComponentConcentration = conc }

                            order discontinuous oneVal [| itm |]
                            |> SectionFoldPolicy.preparationVariables None None
                            |> Expect.equal "should be the concentration" [ conc ]
                        }

                        test "two components show the substance orderable concentration and the orderable quantity" {
                            orderWith
                                discontinuous
                                oneVal
                                [|
                                    comp "c1" [| item "a" false oneVal |]
                                    comp "c2" [| item "b" false oneVal |]
                                |]
                            |> SectionFoldPolicy.preparationVariables None None
                            |> List.length
                            |> Expect.equal "should be two" 2
                        }

                        test "two components of a continuous order show the substance orderable quantity" {
                            orderWith
                                continuous
                                oneVal
                                [|
                                    comp "c1" [| item "a" false oneVal |]
                                    comp "c2" [| item "b" false oneVal |]
                                |]
                            |> SectionFoldPolicy.preparationVariables None None
                            |> List.length
                            |> Expect.equal "should be two" 2
                        }
                    ]

                testList
                    "doseAndAdministrationSolved"
                    [
                        test "a dose per time with a range is not solved" {
                            doseRange
                            |> SectionFoldPolicy.doseAndAdministrationSolved false None None
                            |> Expect.isFalse "should not be solved"
                        }

                        test "every value single is solved" {
                            let itm = item "a" false oneVal

                            order discontinuous oneVal [| itm |]
                            |> SectionFoldPolicy.doseAndAdministrationSolved false None (Some itm.Name)
                            |> Expect.isTrue "should be solved"
                        }

                        test "a dose with two values is not solved" {
                            let itm = item "a" false twoVals

                            order discontinuous oneVal [| itm |]
                            |> SectionFoldPolicy.doseAndAdministrationSolved false None (Some itm.Name)
                            |> Expect.isFalse "should not be solved"
                        }

                        test "an administration value with two values is not solved" {
                            let itm = item "a" false oneVal

                            order discontinuous twoVals [| itm |]
                            |> SectionFoldPolicy.doseAndAdministrationSolved false None (Some itm.Name)
                            |> Expect.isFalse "should not be solved"
                        }

                        test "a frequency with a range is not solved" {
                            let itm = item "a" false oneVal
                            let ord = order discontinuous oneVal [| itm |]

                            { ord with Schedule = { ord.Schedule with Frequency = range } }
                            |> SectionFoldPolicy.doseAndAdministrationSolved false None (Some itm.Name)
                            |> Expect.isFalse "should not be solved"
                        }

                        test "a continuous order without a dose rate is not solved" {
                            let itm = item "a" false oneVal

                            order continuous noVals [| itm |]
                            |> SectionFoldPolicy.doseAndAdministrationSolved false None (Some itm.Name)
                            |> Expect.isFalse "should not be solved"
                        }
                    ]

                testList
                    "preparationOpens"
                    [
                        test
                            "opens when the dose and the administration are solved and a preparation value is still to pick" {
                            twoComponents oneVal twoVals
                            |> SectionFoldPolicy.preparationOpens false None None
                            |> Expect.isTrue "should open"
                        }

                        test "stays folded when the preparation is solved as well" {
                            twoComponents oneVal oneVal
                            |> SectionFoldPolicy.preparationOpens false None None
                            |> Expect.isFalse "should stay folded"
                        }

                        test "stays folded while the dose is not solved" {
                            twoComponents twoVals twoVals
                            |> SectionFoldPolicy.preparationOpens false None None
                            |> Expect.isFalse "should stay folded"
                        }

                        test "stays folded while the administration is not solved" {
                            let ord = twoComponents oneVal twoVals

                            { ord with Schedule = { ord.Schedule with Frequency = twoVals } }
                            |> SectionFoldPolicy.preparationOpens false None None
                            |> Expect.isFalse "should stay folded"
                        }

                        test "stays folded while the dose per time shows a range" {
                            doseRange
                            |> SectionFoldPolicy.preparationOpens false None None
                            |> Expect.isFalse "should stay folded"
                        }

                        test "stays folded without preparation variables" {
                            order discontinuous oneVal [| item "a" false oneVal |]
                            |> SectionFoldPolicy.preparationOpens false None None
                            |> Expect.isFalse "should stay folded"
                        }

                        test
                            "opens on a continuous order with a single dose quantity, a rate list and a component quantity still to pick" {
                            let ord = order continuous oneVal [| item "a" false oneVal |]
                            let cmp = { ord.Orderable.Components[0] with OrderableQuantity = twoVals }

                            { ord with
                                Order.Orderable.Dose.Rate = twoVals
                                Order.Orderable.Components = [| cmp |]
                            }
                            |> SectionFoldPolicy.preparationOpens false None None
                            |> Expect.isTrue "should open"
                        }
                    ]

                testList
                    "isOpen"
                    [
                        test "folded while the rule does not open the preparation" {
                            SectionFoldPolicy.initial false
                            |> SectionFoldPolicy.isOpen
                            |> Expect.isFalse "should be folded"
                        }

                        test "open when the rule opens the preparation" {
                            SectionFoldPolicy.initial true
                            |> SectionFoldPolicy.isOpen
                            |> Expect.isTrue "should be open"
                        }
                    ]

                testList
                    "toggle"
                    [
                        test "opens a folded preparation" {
                            SectionFoldPolicy.initial false
                            |> SectionFoldPolicy.toggle
                            |> SectionFoldPolicy.isOpen
                            |> Expect.isTrue "should be open"
                        }

                        test "folds an open preparation" {
                            SectionFoldPolicy.initial true
                            |> SectionFoldPolicy.toggle
                            |> SectionFoldPolicy.isOpen
                            |> Expect.isFalse "should be folded"
                        }

                        test "a second toggle undoes the first" {
                            SectionFoldPolicy.initial false
                            |> SectionFoldPolicy.toggle
                            |> SectionFoldPolicy.toggle
                            |> SectionFoldPolicy.isOpen
                            |> Expect.isFalse "should be folded again"
                        }
                    ]

                testList
                    "observe"
                    [
                        test "an answer that keeps the outcome of the rule keeps the toggle" {
                            SectionFoldPolicy.initial false
                            |> SectionFoldPolicy.toggle
                            |> SectionFoldPolicy.observe false
                            |> SectionFoldPolicy.isOpen
                            |> Expect.isTrue "should stay open as the user said"
                        }

                        test "an answer that makes the rule open drops the toggle and opens" {
                            SectionFoldPolicy.initial false
                            |> SectionFoldPolicy.toggle
                            |> SectionFoldPolicy.toggle
                            |> SectionFoldPolicy.observe true
                            |> SectionFoldPolicy.isOpen
                            |> Expect.isTrue "should follow the rule and open"
                        }

                        test "an answer that makes the rule fold drops the toggle and folds" {
                            SectionFoldPolicy.initial true
                            |> SectionFoldPolicy.toggle
                            |> SectionFoldPolicy.toggle
                            |> SectionFoldPolicy.observe false
                            |> SectionFoldPolicy.isOpen
                            |> Expect.isFalse "should follow the rule and fold"
                        }

                        test "an answer with the same outcome and no toggle changes nothing" {
                            let fold = SectionFoldPolicy.initial false

                            fold
                            |> SectionFoldPolicy.observe false
                            |> Expect.equal "should be the same fold" fold
                        }

                        test "an answer with a changed outcome is the initial fold of that outcome" {
                            SectionFoldPolicy.initial false
                            |> SectionFoldPolicy.toggle
                            |> SectionFoldPolicy.observe true
                            |> Expect.equal "should be the initial open fold" (SectionFoldPolicy.initial true)
                        }
                    ]

                testList
                    "preparationPending"
                    [
                        test "folded with a preparation value to choose is pending" {
                            SectionFoldPolicy.initial false
                            |> SectionFoldPolicy.preparationPending [ oneVal; twoVals ]
                            |> Expect.isTrue "should be pending"
                        }

                        test "folded with every preparation value single is not pending" {
                            SectionFoldPolicy.initial false
                            |> SectionFoldPolicy.preparationPending [ oneVal ]
                            |> Expect.isFalse "should not be pending"
                        }

                        test "open is not pending" {
                            SectionFoldPolicy.initial true
                            |> SectionFoldPolicy.preparationPending [ twoVals ]
                            |> Expect.isFalse "should not be pending"
                        }
                    ]
            ]
