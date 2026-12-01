namespace Informedica.Utils.Lib.Optics


/// A lens focuses on a part 'b of a whole 'a that is always present.
type Lens<'a, 'b> = ('a -> 'b) * ('b -> 'a -> 'a)


/// A prism focuses on a part 'b of a whole 'a that may or may not be present.
type Prism<'a, 'b> = ('a -> 'b option) * ('b -> 'a -> 'a)


/// A total, bidirectional conversion between 'a and 'b.
type Isomorphism<'a, 'b> = ('a -> 'b) * ('b -> 'a)


/// Gets and sets the value a Lens or a Prism focuses on.
///
/// The Optic, Lens and Prism modules replace the parts of the Aether library this codebase used, because the inline
/// dispatch of Aether across assemblies broke under .NET SDK 10.0.400. A Lens and a Prism here have the same tuple
/// shape of a getter and a setter as in Aether, so the lens and prism values defined elsewhere need no change.
///
/// A value whose name ends in an underscore, such as min_ or fst_, is a lens or a prism, a pair of a getter and a
/// setter, not a plain accessor. Use a plain get or set function to reach a single field, and an optic only where it
/// composes over several levels.
[<RequireQualifiedAccess>]
module Optic =

    /// Get the value a Lens focuses on.
    let get ((getter, _): Lens<'a, 'b>) (a: 'a) : 'b = getter a

    /// Get the value a Prism focuses on, if present.
    let getOpt ((getter, _): Prism<'a, 'b>) (a: 'a) : 'b option = getter a

    /// Set the value a Lens or Prism focuses on. The setter shape
    /// ('b -> 'a -> 'a) is identical for both, so one function covers either
    /// without needing SRTP/inline dispatch to pick between them.
    let set (optic: 'get * ('b -> 'a -> 'a)) (v: 'b) (a: 'a) : 'a = (snd optic) v a


/// Composes a Lens with a Lens, a Prism or an Isomorphism.
[<RequireQualifiedAccess>]
module Lens =

    /// Compose a Lens with a Lens, giving a Lens.
    let composeLens ((g1, s1): Lens<'a, 'b>) ((g2, s2): Lens<'b, 'c>) : Lens<'a, 'c> =
        (g1 >> g2), (fun c a -> s1 (s2 c (g1 a)) a)

    /// Compose a Lens with a Prism, giving a Prism.
    let composePrism ((g1, s1): Lens<'a, 'b>) ((g2, s2): Prism<'b, 'c>) : Prism<'a, 'c> =
        (fun a -> g2 (g1 a)), (fun c a -> s1 (s2 c (g1 a)) a)

    /// Compose a Lens with an Isomorphism, giving a Lens.
    let composeIso ((g1, s1): Lens<'a, 'b>) ((f, t): Isomorphism<'b, 'c>) : Lens<'a, 'c> =
        (fun a -> f (g1 a)), (fun c a -> s1 (t c) a)


/// Composes a Prism with a Lens, a Prism or an Isomorphism.
[<RequireQualifiedAccess>]
module Prism =

    /// Compose a Prism with a Lens, giving a Prism.
    let composeLens ((g1, s1): Prism<'a, 'b>) ((g2, s2): Lens<'b, 'c>) : Prism<'a, 'c> =
        (fun a -> Option.map g2 (g1 a)),
        (fun c a ->
            match Option.map (s2 c) (g1 a) with
            | Some b -> s1 b a
            | None -> a
        )

    /// Compose a Prism with a Prism, giving a Prism.
    let composePrism ((g1, s1): Prism<'a, 'b>) ((g2, s2): Prism<'b, 'c>) : Prism<'a, 'c> =
        (fun a -> Option.bind g2 (g1 a)),
        (fun c a ->
            match Option.map (s2 c) (g1 a) with
            | Some b -> s1 b a
            | None -> a
        )

    /// Compose a Prism with an Isomorphism, giving a Prism.
    let composeIso ((g1, s1): Prism<'a, 'b>) ((f, t): Isomorphism<'b, 'c>) : Prism<'a, 'c> =
        (fun a -> Option.map f (g1 a)), (fun c a -> s1 (t c) a)


/// Holds the Lens onto the first element and the Lens onto the second element of a pair.
///
/// The two lenses match fst_ and snd_ of the Aether library, because the dose rule optics in ZForm.Lib/DoseRule.fs
/// compose onto them directly, as in DoseRange.NormWeight_ >-> fst_.
[<AutoOpen>]
module TupleOptics =

    /// Lens onto the first element of a 2-tuple.
    let fst_: Lens<'a * 'b, 'a> = fst, (fun a (_, b) -> a, b)

    /// Lens onto the second element of a 2-tuple.
    let snd_: Lens<'a * 'b, 'b> = snd, (fun b (a, _) -> a, b)


/// Holds the infix operators to compose a Lens with a Lens and a Prism with a Lens.
///
/// The operators keep the long optic chains in ZForm.Lib/DoseRule.fs readable from left to right. They are plain
/// functions, not inline, so unlike the Aether operators they cannot choose the composition by the kind of optic: >->
/// composes two lenses, >?> composes a prism with a lens, and the compiler rejects the wrong operator. The few places
/// that compose a prism with a prism call Prism.composePrism directly.
[<AutoOpen>]
module Operators =

    /// Compose a Lens with a Lens.
    let (>->) (l1: Lens<'a, 'b>) (l2: Lens<'b, 'c>) : Lens<'a, 'c> = Lens.composeLens l1 l2

    /// Compose a Prism with a Lens.
    let (>?>) (p: Prism<'a, 'b>) (l: Lens<'b, 'c>) : Prism<'a, 'c> = Prism.composeLens p l
