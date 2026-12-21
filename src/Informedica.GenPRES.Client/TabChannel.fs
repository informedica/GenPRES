/// Connects the tabs of GenPRES in one browser profile over a BroadcastChannel, for the hand-over of unsigned orders.
/// A message goes as JSON text, because a structured clone strips the prototypes of the Fable records and unions.
/// Nothing is stored and nothing leaves the browser. A message that does not parse is dropped, so a message of an
/// older or a foreign version cannot break the tab.
module TabChannel

open Fable.Core
open Fable.Core.JsInterop
open Fable.SimpleJson
open Informedica.GenPRES.Client.Core.StateMachines.CarryOverMachine


/// The name of the channel, with the version of the messages.
let channelName = "genpres-carryover-v1"


[<Emit("(typeof BroadcastChannel === 'undefined' ? null : new BroadcastChannel($0))")>]
let private create (name: string) : obj = jsNative


// One channel per tab, opened when it is first used; null in a browser without BroadcastChannel.
let private channel = lazy (create channelName)


/// Sends the message to the other tabs; nothing in a browser without BroadcastChannel.
let post (m: TabMessage) =
    match channel.Value with
    | null -> ()
    | ch -> ch?postMessage (Json.serialize m)


/// Calls receive with each message from another tab, and returns the function that stops listening.
let listen (receive: TabMessage -> unit) =
    match channel.Value with
    | null -> ignore
    | ch ->
        let handler (ev: obj) =
            match Json.tryParseAs<TabMessage>(string ev?data) with
            | Ok m -> receive m
            | Error _ -> ()

        ch?addEventListener ("message", handler)
        fun () -> ch?removeEventListener ("message", handler)
