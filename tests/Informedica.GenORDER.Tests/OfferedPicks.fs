/// The picks the dose dialog offers for an order, used by the tests and by the benchmark ScenarioBench.
module OfferedPicks

open Informedica.GenUnits.Lib
open Informedica.GenSolver.Lib
open Informedica.GenOrder.Lib

module Quantity = OrderVariable.Quantity
module Rate = OrderVariable.Rate
module Concentration = OrderVariable.Concentration


/// The medication the text holds. Throws when the text cannot be parsed.
let parse text =
    match text |> MedicationText.fromString with
    | Ok med -> med
    | Error errs -> invalidOp $"could not parse the medication: %A{errs}"


/// Every medication the dialog is checked on, by name, the single-component ones included. The tpn without
/// KCl keeps more than two components and takes a fifth of the time of the full tpn, whose
/// solved order the golden orders hold.
let fixtures () =
    [
        "amox/clav", Scenarios.amoxClavText |> parse
        "amfo", Scenarios.amfo
        "morfCont", Scenarios.morfCont
        "tpn without KCl",
        { Scenarios.tpn with Components = Scenarios.tpn.Components |> List.filter (fun c -> c.Name <> "KCl 7,4%") }
        "pcmSupp", Scenarios.pcmSupp
        "pcmDrink", Scenarios.pcmDrink
        "cotrim", Scenarios.cotrim
        "prednisolon", Scenarios.prednisolonText |> parse
        "tpn, kalium concentration limit binding", Scenarios.tpnKaliumConcentrationBinding
        "morfCont with NaCl", Scenarios.morfContWithNaCl
        "morfCont with NaCl, one strength", Scenarios.morfContWithNaClOneStrength
    ]


/// The full processing an order goes through before a prescriber sees it, pruned with the caps
/// given.
let processedWith caps ord =
    let run cmd ord =
        ord |> cmd |> OrderProcessor.processPipelineWith caps Logging.noOp

    ord
    |> run CalcMinMax
    |> Result.bind (run IncreaseIncrements)
    |> Result.bind (run CalcValues)
    |> Result.bind (run SolveOrder)


/// The values of an order variable, none when it holds no value set.
let valuesOf ovar =
    ovar
    |> OrderVariable.getValSetValueUnit
    |> Option.map ValueUnit.getValue
    |> Option.defaultValue [||]


/// The lists the dialog offers as picks, with more than one value: the component quantities, the
/// rate and, with at most two components, the item concentrations.
let offered (ord: Order) =
    let cmps = ord.Orderable.Components

    [
        for cmp in cmps do
            cmp.OrderableQuantity |> Quantity.toOrdVar

            if cmps |> List.length <= 2 then
                for itm in cmp.Items do
                    itm.OrderableConcentration |> Concentration.toOrdVar
        ord.Orderable.Dose.Rate |> Rate.toOrdVar
    ]
    |> List.filter (fun ovar -> ovar |> valuesOf |> Array.length > 1)


/// Every value the dialog offers: the name of the order variable and the variable with that value picked.
let picks ord =
    [
        for ovar in ord |> offered do
            for nth in 0 .. (ovar |> valuesOf |> Array.length) - 1 do
                ovar |> OrderVariable.getName |> Variable.Name.toString, ovar |> OrderVariable.setNthValue nth
    ]


/// Solves the order with the picked order variable.
let solvePick picked ord =
    ord
    |> Order.fromOrdVars [ picked ]
    |> Order.solveOrder "pick" false Logging.noOp
