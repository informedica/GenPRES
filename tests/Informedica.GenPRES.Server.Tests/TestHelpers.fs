/// The helpers the tests of the server share: the session callback composed from the members the server calls, and
/// the count of the options of an order context.
module Informedica.GenPRES.Server.Tests.TestHelpers

open ServerApi
open Informedica.GenPRES.Shared.Types


/// The session machine members the tests compose from the members the server calls.
module Session =

    /// Handles the callback from the identity provider: runs redeem and then openAfterRedeem on one state.
    let callback now newId newCode codeMac redeemCode standing ehrPatients send state cb =
        match Session.redeem now redeemCode standing state cb with
        | Session.Redeemed.Answered(state, result, writes) -> state, result, writes
        | Session.Redeemed.Identified(record, identity, standing) ->
            Session.openAfterRedeem now newId newCode codeMac ehrPatients send (record, identity, standing) state


/// The options of an order context the tests count.
module Ctx =

    open Informedica.GenPRES.Shared.Models.OrderContext


    /// What a user picks from: a filter field, the diluents, the components, the scenarios, or the values of an
    /// order variable.
    [<RequireQualifiedAccess>]
    type Options =
        | Filter of FilterField
        | Diluents
        | Components
        | Scenarios
        | Variable of Target


    /// Returns the number of options. For a variable it is 0 when the variable has no values or the context does
    /// not have exactly one scenario.
    let count options (ctx: OrderContext) =
        match options with
        | Options.Filter Indication -> ctx.Filter.Indications.Length
        | Options.Filter Generic -> ctx.Filter.Generics.Length
        | Options.Filter Route -> ctx.Filter.Routes.Length
        | Options.Filter Form -> ctx.Filter.Forms.Length
        | Options.Filter DoseType -> ctx.Filter.DoseTypes.Length
        | Options.Diluents -> ctx.Filter.Diluents.Length
        | Options.Components -> ctx.Filter.Components.Length
        | Options.Scenarios -> ctx.Scenarios.Length
        | Options.Variable target ->
            match ctx.Scenarios with
            | [| sc |] ->
                sc.Order
                |> Target.tryGet target
                |> Option.map (values >> Array.length)
                |> Option.defaultValue 0
            | _ -> 0
