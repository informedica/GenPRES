namespace Hooks


/// Holds the hook that lets the browser ask for confirmation before the page is left while there is unsigned work.
module LeaveGuard =


    open Browser
    open Fable.Core.JsInterop
    open Feliz


    /// Asks before the page is left while unsignedWork is true. The listener is added once and
    /// reads the latest value through a ref.
    let useLeaveGuard unsignedWork =
        let workRef = React.useRef unsignedWork
        workRef.current <- unsignedWork

        React.useEffectOnce (fun () ->
            let guard (ev: Browser.Types.Event) =
                if workRef.current then
                    ev.preventDefault ()
                    // the browser shows its own dialog; older browsers need a returnValue for it
                    ev?returnValue <- ""

            window.addEventListener ("beforeunload", guard)

            fun () -> window.removeEventListener ("beforeunload", guard)
        )
