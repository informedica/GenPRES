namespace Components


/// Renders a view again only when one of the values it depends on changed.
module Memo =


    open System
    open Fable.Core
    open Fable.Core.JsInterop
    open Feliz


    /// The props of a memoized view: the values the view depends on and the function that renders the view.
    type Props =
        {|
            deps: obj[]
            render: unit -> JSX.Element
        |}


    /// Compares two values by structure: arrays and plain objects field by field, F# values by their Equals, and
    /// functions and React elements by reference. The equality of Fable would walk into the fibers of a React element.
    let deepEqualJs: Func<obj, obj, bool> =
        emitJsExpr
            ()
            """(function eq(a, b) {
            if (a === b) return true;
            if (a == null || b == null || typeof a !== 'object' || typeof b !== 'object') return false;
            if (a.$$typeof || b.$$typeof) return false;
            if (Array.isArray(a)) {
                if (!Array.isArray(b) || a.length !== b.length) return false;
                for (let i = 0; i < a.length; i++) if (!eq(a[i], b[i])) return false;
                return true;
            }
            if (typeof a.Equals === 'function') { try { return a.Equals(b); } catch (e) { return false; } }
            if (Object.getPrototypeOf(a) !== Object.prototype || Object.getPrototypeOf(b) !== Object.prototype) return false;
            const ka = Object.keys(a), kb = Object.keys(b);
            if (ka.length !== kb.length) return false;
            for (const k of ka) if (!eq(a[k], b[k])) return false;
            return true;
        })"""


    /// Whether two values are equal by structure, as deepEqualJs compares them.
    let deepEqual (a: obj) (b: obj) = deepEqualJs.Invoke(a, b)


    /// Whether the dependencies of two props are equal by structure.
    let sameDeps (a: Props) (b: Props) =
        a.deps.Length = b.deps.Length && Array.forall2 deepEqual a.deps b.deps


    /// The React memo component that renders the element of render, and skips a render when sameDeps holds.
    let memo = React.memo ((fun (p: Props) -> p.render () |> toReact), areEqual = sameDeps)


    /// Renders the element of render, again only when one of deps changed. deps holds the Deps of every interface
    /// the view reads, and an array of the other values its props and handlers use.
    let View (deps: obj[] list) (render: unit -> JSX.Element) : JSX.Element =
        React.memoRender (
            memo,
            {|
                deps = Array.concat deps
                render = render
            |}
        )
        |> unbox


    /// Returns the value of the previous render when the new value is equal to it by structure, so that the reference
    /// stays the same while the value does not change.
    let useStable value =
        let r = React.useRef value

        if not (deepEqual (box r.current) (box value)) then
            r.current <- value

        r.current


    /// Returns one function for the life of the component, which calls the function f of the latest render.
    let useStableFn f =
        let r = React.useRef f
        r.current <- f
        React.useMemo ((fun () -> fun a -> r.current a), [||])
