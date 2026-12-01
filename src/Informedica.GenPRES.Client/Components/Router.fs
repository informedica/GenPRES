namespace Components


/// Renders the router element and passes the segments of each changed url to the handler of the caller.
module Router =


    open Feliz
    open Feliz.Router


    [<ReactComponent>]
    let View (props: {| onUrlChanged: string list -> unit |}) = React.router [ router.onUrlChanged props.onUrlChanged ]
