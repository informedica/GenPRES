namespace Informedica.GenPRES.Client.Core.Helpers

/// Models a server response the way the page shows it: not requested yet, loading, loaded, or reloading while the last
/// response stays on screen.
[<AutoOpen>]
module Deferred =

    /// A value fetched from the server. Pages render Resolved and Refreshing alike, so the screen
    /// stays filled during a reload, and act on Resolved only.
    type Deferred<'t> =
        /// Not requested yet.
        | HasNotStartedYet
        /// Requested, with nothing to show yet.
        | InProgress
        /// Loaded.
        | Resolved of 't
        /// Requested again, with the last value still shown.
        | Refreshing of 't


    /// Maps a Deferred value, reads the value as an option or with a default, and starts a reload that keeps the last
    /// value shown.
    module Deferred =

        /// Transforms the value, in whichever state holds one.
        let map (transform: 'T -> 'U) (deferred: Deferred<'T>) : Deferred<'U> =
            match deferred with
            | HasNotStartedYet -> HasNotStartedYet
            | InProgress -> InProgress
            | Resolved value -> Resolved(transform value)
            | Refreshing value -> Refreshing(transform value)


        /// The value, or the default while there is none.
        let defaultValue defVal =
            function
            | HasNotStartedYet
            | InProgress -> defVal
            | Resolved value
            | Refreshing value -> value


        /// The value, if there is one.
        let toOption =
            function
            | HasNotStartedYet
            | InProgress -> None
            | Resolved value
            | Refreshing value -> Some value


        /// Starts a reload: Refreshing when there is a value to keep showing, InProgress otherwise.
        let refresh =
            function
            | Resolved value
            | Refreshing value -> Refreshing value
            | HasNotStartedYet
            | InProgress -> InProgress
