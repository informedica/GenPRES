/// The helpers that hold a component to one combination of item concentrations, and that join the
/// orders per combination again.
module ConcentrationTests

open Informedica.Utils.Lib.BCL
open Informedica.GenUnits.Lib
open Informedica.GenOrder.Lib

open Expecto
open Expecto.Flip


module ValueRange = Informedica.GenSolver.Lib.Variable.ValueRange
module Minimum = ValueRange.Minimum
module Component = Order.Orderable.Component


let mL (vs: int list) =
    vs
    |> List.map BigRational.fromInt
    |> List.toArray
    |> ValueUnit.withUnit Units.Volume.milliLiter


/// A min, increment and max in mL, each limit inclusive.
let minIncrMax min incr max =
    ValueRange.create
        (mL [ min ] |> Minimum.create true |> Some)
        (mL [ incr ] |> ValueRange.Increment.create |> Some)
        (mL [ max ] |> ValueRange.Maximum.create true |> Some)
        None


let valSet vs =
    mL vs |> ValueRange.ValueSet.create |> Informedica.GenSolver.Lib.Types.ValSet


let unionRanges = Variable.ValueRange.unionRanges


/// The first component of the order of the medication, as it is built.
let firstComponent med =
    (med |> Tests.TestOrder.toOrder).Orderable.Components |> List.head


/// The values an item holds its component concentration to, per item.
let itemConcentrations (cmp: Component) =
    cmp.Items
    |> List.map (fun itm ->
        itm.ComponentConcentration
        |> OrderVariable.Concentration.toOrdVar
        |> _.DefinedConstraints
        |> Constraints.getValues
        |> Option.map (ValueRange.ValueSet.toValueUnit >> ValueUnit.getValue)
    )


/// The number of strengths each item of a component holds.
let strengthCounts (cmp: Component) =
    cmp.Items
    |> List.map (fun itm ->
        itm.ComponentConcentration
        |> OrderVariable.Concentration.toOrdVar
        |> OrderVariable.tryValueList
        |> Option.map ValueRange.ValueSet.count
        |> Option.defaultValue 1
    )


/// The number of strengths an item concentration holds.
let strengthCount ovar =
    ovar
    |> OrderVariable.tryValueList
    |> Option.map ValueRange.ValueSet.count
    |> Option.defaultValue 1


/// A volume order variable with the range.
let volume vr =
    let ovar =
        OrderVariable.createNew ("test" |> Informedica.GenSolver.Lib.Variable.Name.createExc) Units.Volume.milliLiter

    { ovar with OrderVariable.Variable.Values = vr }


[<Tests>]
let tests =
    testList
        "concentrations"
        [
            testList
                "ValueRange.unionRanges"
                [
                    test "the same range twice is that range" {
                        [ minIncrMax 1 1 3; minIncrMax 1 1 3 ]
                        |> unionRanges 10
                        |> Expect.equal "the range" (minIncrMax 1 1 3)
                    }

                    test "ranges that can be listed give one list" {
                        [ valSet [ 1; 3 ]; minIncrMax 2 2 6 ]
                        |> unionRanges 10
                        |> Expect.equal "1, 2, 3, 4 and 6 mL" (valSet [ 1; 2; 3; 4; 6 ])
                    }

                    test "ranges past the cap give the lowest minimum and highest maximum on their increments" {
                        // the increments 1 and 2 mL: 2 is a multiple of 1, so 1 mL remains
                        [ minIncrMax 1 1 100; minIncrMax 50 2 200 ]
                        |> unionRanges 10
                        |> Expect.equal "1 to 200 mL on 1 mL" (minIncrMax 1 1 200)
                    }
                ]

            testList
                "ValueRange.hullOnIncrement"
                [
                    test "a value set beside a range past the cap keeps the increment of the range" {
                        let vrs = [ valSet [ 70 ]; minIncrMax 300 1 750 ]

                        vrs
                        |> unionRanges 10
                        |> ValueRange.getIncr
                        |> Expect.isNone "the union has no increment"

                        vrs
                        |> Variable.ValueRange.hullOnIncrement
                        |> Expect.equal "70 to 750 mL on 1 mL" (minIncrMax 70 1 750)
                    }

                    test "a value off the increment adds itself as an increment" {
                        [ valSet [ 3 ]; minIncrMax 10 2 20 ]
                        |> Variable.ValueRange.hullOnIncrement
                        |> Expect.equal
                            "3 to 20 mL on 2 and 3 mL"
                            (ValueRange.create
                                (mL [ 3 ] |> Minimum.create true |> Some)
                                (mL [ 2; 3 ] |> ValueRange.Increment.create |> Some)
                                (mL [ 20 ] |> ValueRange.Maximum.create true |> Some)
                                None)
                    }

                    test "the same range twice is that range" {
                        [ minIncrMax 1 1 3; minIncrMax 1 1 3 ]
                        |> Variable.ValueRange.hullOnIncrement
                        |> Expect.equal "the range" (minIncrMax 1 1 3)
                    }
                ]

            testList
                "ValueRange.valueSetToRangeOnIncrement"
                [
                    test "a value set runs from its lowest to its highest value on the increment of its values" {
                        valSet [ 2; 4; 6 ]
                        |> Variable.ValueRange.valueSetToRangeOnIncrement
                        |> Expect.equal "2 to 6 mL on 2 mL" (minIncrMax 2 2 6)

                        valSet [ 2; 3; 6 ]
                        |> Variable.ValueRange.valueSetToRangeOnIncrement
                        |> Expect.equal
                            "2 to 6 mL on 2 and 3 mL"
                            (ValueRange.create
                                (mL [ 2 ] |> Minimum.create true |> Some)
                                (mL [ 2; 3 ] |> ValueRange.Increment.create |> Some)
                                (mL [ 6 ] |> ValueRange.Maximum.create true |> Some)
                                None)
                    }

                    test "one value and a range stay as they are" {
                        [ valSet [ 5 ]; minIncrMax 1 1 3 ]
                        |> List.map Variable.ValueRange.valueSetToRangeOnIncrement
                        |> Expect.equal "unchanged" [ valSet [ 5 ]; minIncrMax 1 1 3 ]
                    }
                ]

            testList
                "ValueRange.valueSetToMinMax"
                [
                    test "a value set runs from its lowest to its highest value without an increment" {
                        valSet [ 2; 3; 6 ]
                        |> Variable.ValueRange.valueSetToMinMax
                        |> Expect.equal
                            "2 to 6 mL"
                            (ValueRange.create
                                (mL [ 2 ] |> Minimum.create true |> Some)
                                None
                                (mL [ 6 ] |> ValueRange.Maximum.create true |> Some)
                                None)
                    }

                    test "one value and a range stay as they are" {
                        [ valSet [ 5 ]; minIncrMax 1 1 3 ]
                        |> List.map Variable.ValueRange.valueSetToMinMax
                        |> Expect.equal "unchanged" [ valSet [ 5 ]; minIncrMax 1 1 3 ]
                    }
                ]

            testList
                "OrderVariable"
                [
                    test "fixToValues sets the value lists and narrows the range, unless the range is set back" {
                        let ovar = minIncrMax 1 1 10 |> volume
                        let vu = mL [ 2; 4 ]

                        match ovar |> OrderVariable.fixToValues (fun _ -> false) vu with
                        | None -> failtest "the range keeps 2 and 4 mL"
                        | Some fixedOvar ->
                            fixedOvar.Variable.Values |> Expect.equal "narrowed" (valSet [ 2; 4 ])

                            fixedOvar.DefinedConstraints
                            |> Constraints.getValues
                            |> Expect.equal "the defined list" (vu |> ValueRange.ValueSet.create |> Some)

                        ovar
                        |> OrderVariable.fixToValues (fun _ -> true) vu
                        |> Option.map _.Variable.Values
                        |> Expect.equal "the range kept" (Some(minIncrMax 1 1 10))
                    }

                    test "fixToValues gives none when the range keeps no value" {
                        minIncrMax 1 1 10
                        |> volume
                        |> OrderVariable.fixToValues (fun _ -> false) (mL [ 20 ])
                        |> Expect.isNone "20 mL lies outside 1 to 10 mL"
                    }

                    test "tryValueList gives the list of the range, else of the constraints" {
                        valSet [ 1; 2 ]
                        |> volume
                        |> OrderVariable.tryValueList
                        |> Expect.equal "the range" (mL [ 1; 2 ] |> ValueRange.ValueSet.create |> Some)

                        minIncrMax 1 1 10
                        |> volume
                        |> OrderVariable.tryValueList
                        |> Expect.isNone "no list"
                    }

                    test "unionPerConcentration joins the ranges and keeps the constraints of the original" {
                        let orig = minIncrMax 1 1 10 |> volume

                        OrderVariable.unionPerConcentration
                            10
                            false
                            orig
                            [ valSet [ 1 ] |> volume; valSet [ 3 ] |> volume ]
                        |> fun ovar -> ovar.Variable.Values, ovar.CalculatedConstraints
                        |> Expect.equal
                            "1 and 3 mL, the original constraints"
                            (valSet [ 1; 3 ], orig.CalculatedConstraints)
                    }
                ]

            testList
                "Component.concentrations"
                [
                    test "a component with products gives one component per product, each held to its strengths" {
                        for med, n in
                            [
                                Scenarios.amoxClavText |> Tests.TestOrder.parse, 2
                                Scenarios.amoxClavEveryCombinationText |> Tests.TestOrder.parse, 4
                            ] do
                            let cmps = med |> firstComponent |> Component.concentrations (fun _ -> true)
                            cmps |> List.length |> Expect.equal "one per product" n

                            cmps
                            |> List.forall (itemConcentrations >> List.forall (Option.exists (Array.length >> (=) 1)))
                            |> Expect.isTrue "every item held to one strength"

                            cmps
                            |> List.map itemConcentrations
                            |> List.distinct
                            |> List.length
                            |> Expect.equal "different strengths" n
                    }

                    test "products with the same strengths stay together, with their contents as one list" {
                        let cmp = Scenarios.amoxClavText |> Tests.TestOrder.parse |> firstComponent
                        let p = cmp.Products |> List.head
                        let twin = { p with FormQuantities = mL [ 999 ] |> Some }
                        let cmp = { cmp with Products = twin :: cmp.Products }

                        let cmps = cmp |> Component.concentrations (fun _ -> true)
                        cmps |> List.length |> Expect.equal "still one per strength" 2

                        cmps
                        |> List.exists (fun c ->
                            c.ComponentQuantity
                            |> OrderVariable.Quantity.toOrdVar
                            |> _.DefinedConstraints
                            |> Constraints.getValues
                            |> Option.exists (fun vs ->
                                vs
                                |> ValueRange.ValueSet.toValueUnit
                                |> ValueUnit.getValue
                                |> Array.contains 999N
                            )
                        )
                        |> Expect.isTrue "the twin's content is in the list"
                    }

                    test "a product with a form quantity without values counts as no known content" {
                        let cmp = Scenarios.amoxClavText |> Tests.TestOrder.parse |> firstComponent
                        let empty = [||] |> ValueUnit.withUnit Units.Volume.milliLiter

                        let cmp =
                            { cmp with
                                Products = cmp.Products |> List.map (fun p -> { p with FormQuantities = Some empty })
                            }

                        let cmps = cmp |> Component.concentrations (fun _ -> true)
                        cmps |> List.length |> Expect.equal "one per product" 2

                        cmps
                        |> List.forall (fun c -> c.ComponentQuantity = cmp.ComponentQuantity)
                        |> Expect.isTrue "the content left as it is"
                    }

                    test "a component without products gives every combination of its item strengths" {
                        for med in [ Scenarios.cotrim; Scenarios.pcmSupp ] do
                            let cmp = med |> firstComponent

                            cmp
                            |> Component.concentrations (fun _ -> true)
                            |> List.length
                            |> Expect.equal
                                "the product of the strength counts"
                                (cmp |> strengthCounts |> List.fold (*) 1)
                    }

                    test "a combination that keeps no value of a variable the action keeps drops out" {
                        let cmp = Scenarios.pcmSupp |> firstComponent
                        let itm = cmp.Items |> List.head

                        let cnc = itm.ComponentConcentration |> OrderVariable.Concentration.toOrdVar

                        // the first, lowest, strength in the unit of the list
                        let one =
                            cnc
                            |> OrderVariable.tryValueList
                            |> Option.map ValueRange.ValueSet.toValueUnit
                            |> Option.map (fun vu ->
                                vu
                                |> ValueUnit.getValue
                                |> Array.head
                                |> ValueUnit.singleWithUnit (vu |> ValueUnit.getUnit)
                            )
                            |> Option.defaultWith (fun () -> failtest "no strengths")

                        // held below the second strength by a maximum, so only the first strength fits and the
                        // strengths still come from the constraints
                        let held =
                            { cnc with
                                OrderVariable.Variable.Values =
                                    ValueRange.create None None (one |> ValueRange.Maximum.create true |> Some) None
                            }

                        let cmp = { cmp with Items = [ { itm with ComponentConcentration = held |> Concentration } ] }

                        cmp
                        |> Component.concentrations (fun _ -> false)
                        |> List.length
                        |> Expect.equal "the held strength only" 1

                        cmp
                        |> Component.concentrations (fun _ -> true)
                        |> List.length
                        |> Expect.equal "every strength when the action sets back" (cnc |> strengthCount)
                    }
                ]

            testList
                "the split per concentration"
                [
                    let caps = Order.ValueCaps.defaults
                    let logger = OrderLogging.noOp

                    let effects action ord =
                        ord
                        |> OrderProcessor.OrderAction.effects action
                        |> Result.defaultWith (fun f -> failtest $"no effects: %A{f}")

                    let whole action ord =
                        ord |> OrderProcessor.OrderEffect.run caps logger (ord |> effects action)

                    let values (ovar: OrderVariable) =
                        ovar
                        |> OrderVariable.getValSetValueUnit
                        |> Option.map (ValueUnit.getBaseValue >> Set.ofArray)
                        |> Option.defaultValue Set.empty

                    let amoxDose (ord: Order) =
                        ord.Orderable.Components
                        |> List.head
                        |> _.Items
                        |> List.head
                        |> _.Dose.Quantity
                        |> OrderVariable.Quantity.toOrdVar

                    test "an order with one combination of concentrations runs its effects as they are" {
                        [
                            for name, med in Tests.ReferenceTests.fixtures () do
                                let ord = med |> Tests.TestOrder.toOrder

                                if ord |> Order.splitPerConcentration 16 (fun _ -> true) |> List.length = 1 then
                                    match
                                        ord
                                        |> OrderProcessor.OrderAction.run caps logger [ OrderAction.CalcConstraints ],
                                        ord |> whole OrderAction.CalcConstraints
                                    with
                                    | Ok a, Ok b when a = b -> ()
                                    | _ -> name
                        ]
                        |> Expect.isEmpty "the same order"
                    }

                    test "amoxClav in four products offers the dose each product reaches, and no other" {
                        let ord =
                            Scenarios.amoxClavEveryCombinationText
                            |> Tests.TestOrder.parse
                            |> Tests.TestOrder.toOrder
                        let parts = ord |> Order.splitPerConcentration 16 (fun _ -> true)
                        parts |> List.length |> Expect.equal "four products" 4

                        let perPart =
                            parts
                            |> List.choose (whole OrderAction.CalcConstraints >> Result.toOption)
                            |> List.map (amoxDose >> values)
                            |> Set.unionMany

                        match
                            ord
                            |> OrderProcessor.OrderAction.run caps logger [ OrderAction.CalcConstraints ]
                        with
                        | Error(_, f) -> failtest $"not created: %A{f}"
                        | Ok created ->
                            created
                            |> amoxDose
                            |> values
                            |> Expect.equal "the doses of the products" perPart

                            ord
                            |> whole OrderAction.CalcConstraints
                            |> Result.toOption
                            |> Option.map (amoxDose >> values >> Set.count)
                            |> Expect.equal "the whole order offers one dose" (Some 1)
                    }

                    test "a list beside a stepped range that cannot be listed is no listed union" {
                        let ord = Scenarios.pcmDrink |> Tests.TestOrder.toOrder
                        let qty = ord.Orderable.Dose.Quantity |> OrderVariable.Quantity.toOrdVar
                        let withRange vr =
                            ord |> Order.fromOrdVars [ { qty with OrderVariable.Variable.Values = vr } ]

                        let stepped max =
                            ValueRange.create
                                (mL [ 2 ] |> Minimum.create true |> Some)
                                (mL [ 2 ] |> ValueRange.Increment.create |> Some)
                                (mL [ max ] |> ValueRange.Maximum.create true |> Some)
                                None

                        [
                            [ withRange (valSet [ 1 ]); withRange (stepped 1000) ]
                            |> Order.isListedUnion Set.empty 200
                            [ withRange (valSet [ 1 ]); withRange (stepped 20) ]
                            |> Order.isListedUnion Set.empty 200
                        ]
                        |> Expect.equal "the long stepped range is not, the short one is" [ false; true ]
                    }

                    test "a variable left out of the check does not stop a listed union" {
                        let ord = Scenarios.pcmDrink |> Tests.TestOrder.toOrder
                        let qty = ord.Orderable.Dose.Quantity |> OrderVariable.Quantity.toOrdVar
                        let withRange vr =
                            ord |> Order.fromOrdVars [ { qty with OrderVariable.Variable.Values = vr } ]

                        [ withRange (valSet [ 1 ]); withRange (minIncrMax 2 2 1000) ]
                        |> Order.isListedUnion (Set.singleton qty.Variable.Name) 200
                        |> Expect.isTrue "the dose quantity is left out"
                    }

                    test "the waiting rates are the rates of a timed order only" {
                        let names med = med |> Tests.TestOrder.toOrder |> Order.waitingRateNames
                        let timed = Scenarios.amfoWithNaClTwoStrengthsTimed |> Tests.TestOrder.toOrder

                        timed
                        |> Order.waitingRateNames
                        |> Set.contains (timed.Orderable.Dose.Rate |> OrderVariable.Rate.toOrdVar).Variable.Name
                        |> Expect.isTrue "the timed order waits with its rate"

                        Scenarios.pcmDrink |> names |> Expect.isEmpty "a drink has no waiting rate"
                    }

                    test "a waiting rate offers no values until the dose quantity has one value" {
                        let ord = Scenarios.amfoTwoStrengthsTimedOneHour |> Tests.TestOrder.toOrder
                        let run action o = o |> OrderProcessor.OrderAction.run caps logger [ action ]
                        let listed (o: Order) =
                            o
                            |> Order.toOrdVars
                            |> List.filter (fun ovar -> o |> Order.waitingRateNames |> Set.contains ovar.Variable.Name)
                            |> List.filter OrderVariable.hasValues
                            |> List.map (_.Variable.Name >> Name.toString)

                        let doseQty (o: Order) = o.Orderable.Dose.Quantity |> OrderVariable.Quantity.toOrdVar

                        match
                            ord
                            |> run OrderAction.CalcConstraints
                            |> Result.bind (run OrderAction.CalcValues)
                        with
                        | Error(_, f) -> failtest $"no values: %A{f}"
                        | Ok withValues ->
                            withValues
                            |> doseQty
                            |> OrderVariable.isSolved
                            |> Expect.isFalse "several dose quantities"
                            withValues |> listed |> Expect.isEmpty "no waiting rate is a list"

                            match
                                ChangeProperty(withValues, SetNthOrderableDoseQuantity 0)
                                |> OrderProcessor.processPipeline logger
                            with
                            | Error(_, msgs) -> failtest $"the dose pick fails: %A{msgs}"
                            | Ok picked ->
                                picked |> doseQty |> OrderVariable.isSolved |> Expect.isTrue "one dose quantity"

                                picked.Orderable.Dose
                                |> Order.Orderable.Dose.rateIsRange
                                |> Expect.isFalse "the rate stage made the rate list"
                    }

                    test "an item orderable concentration offers no values until the orderable quantity has one value" {
                        let ord = Scenarios.amfoTwoStrengths |> Tests.TestOrder.toOrder
                        let run action o = o |> OrderProcessor.OrderAction.run caps logger [ action ]
                        let orbQty (o: Order) = o.Orderable.OrderableQuantity |> OrderVariable.Quantity.toOrdVar

                        let concentrations (o: Order) =
                            [
                                for c in o.Orderable.Components do
                                    for i in c.Items do
                                        i.OrderableConcentration |> OrderVariable.Concentration.toOrdVar
                            ]

                        match
                            ord
                            |> run OrderAction.CalcConstraints
                            |> Result.bind (run OrderAction.CalcValues)
                        with
                        | Error(_, f) -> failtest $"no values: %A{f}"
                        | Ok withValues ->
                            withValues
                            |> orbQty
                            |> OrderVariable.isSolved
                            |> Expect.isFalse "several orderable quantities"

                            withValues
                            |> concentrations
                            |> List.filter OrderVariable.hasValues
                            |> Expect.isEmpty "no item orderable concentration is a list"

                            match
                                ChangeProperty(withValues, SetNthOrderableQuantity 0)
                                |> OrderProcessor.processPipeline logger
                            with
                            | Error(_, msgs) -> failtest $"the orderable quantity pick fails: %A{msgs}"
                            | Ok picked ->
                                picked
                                |> orbQty
                                |> OrderVariable.isSolved
                                |> Expect.isTrue "one orderable quantity"

                                picked
                                |> concentrations
                                |> List.forall (fun ovar ->
                                    ovar |> OrderVariable.hasValues || ovar |> OrderVariable.isSolved
                                )
                                |> Expect.isTrue "every item orderable concentration holds one value or a list"
                    }

                    test "an order whose union per concentration cannot be listed is created whole" {
                        let ord = Scenarios.amfoWithNaClTwoStrengthsTimed |> Tests.TestOrder.toOrder

                        ord
                        |> Order.splitPerConcentration 16 (fun _ -> true)
                        |> List.length
                        |> Expect.equal "two NaCl strengths" 2

                        match
                            ord
                            |> OrderProcessor.OrderAction.run caps logger [ OrderAction.CalcConstraints ],
                            ord |> whole OrderAction.CalcConstraints
                        with
                        | Ok a, Ok b -> a |> Expect.equal "the whole order" b
                        | _ -> failtest "not created"
                    }

                    testList
                        "the original order of a recalculation"
                        [
                            let solved =
                                lazy (Scenarios.amoxClavText |> Tests.TestOrder.parse |> Tests.TestOrder.processed)

                            let parts (ord: Order) = ord |> Order.splitPerConcentration 16 (fun _ -> true)

                            // whether the effects for the order of one combination keep the original
                            let keeps original part =
                                [
                                    OrderEffect.EnumerateOrderVariableValues(
                                        ValueCap.Larger,
                                        RateList.WithRate,
                                        Some original
                                    )
                                ]
                                |> OrderProcessor.OrderEffect.forConcentration part
                                |> List.exists (
                                    function
                                    | OrderEffect.EnumerateOrderVariableValues(_, _, Some _) -> true
                                    | _ -> false
                                )

                            test "the original is kept for the product it holds, and dropped for the other" {
                                let ord = solved.Value

                                ord
                                |> parts
                                |> List.map (keeps ord)
                                |> List.sort
                                |> Expect.equal "one product keeps it" [ false; true ]
                            }

                            test "an original that holds no single concentration is kept for every product" {
                                let ord = solved.Value
                                let created = Scenarios.amoxClavText |> Tests.TestOrder.parse |> Tests.TestOrder.toOrder

                                ord
                                |> parts
                                |> List.map (keeps created)
                                |> Expect.equal "both keep it" [ true; true ]
                            }

                            test "after each recalculation the value the field held is offered again" {
                                let ord = solved.Value

                                [
                                    for cmd, ovarRef, _ in ord |> OrderReCalcTests.reCalcs do
                                        let before = ovarRef |> OrderProcessor.OrderVariableReference.tryGet ord

                                        match before, ord |> OrderReCalcTests.reCalc cmd with
                                        | Some b, Ok after when b |> OrderVariable.isWithinConstraints true ->
                                            let offered =
                                                ovarRef
                                                |> OrderProcessor.OrderVariableReference.tryGet after
                                                |> Option.map values
                                                |> Option.defaultValue Set.empty

                                            if Set.isSubset (b |> values) offered |> not then
                                                $"%A{cmd}"
                                        | _ -> ()
                                ]
                                |> Expect.isEmpty "the held value offered"
                            }
                        ]
                ]
        ]
