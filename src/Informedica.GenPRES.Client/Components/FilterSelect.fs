namespace Components


/// Shows a clearable select that filters a list: a scrolling list, a box to type into, or either one depending on the
/// size of the screen.
module FilterSelect =


    /// Shows a clearable filter select with the options xs, disabled when enabled is false.
    let scrollWhen enabled lbl selected dispatch xs =
        PickField.View
            {|
                label = lbl
                options = xs
                selected = selected
                onChange = dispatch
                clearable = true
                isLoading = false
                enabled = enabled
                shape = PickField.Shape.Scroll
            |}


    /// A filter select that can always be used.
    let scroll lbl selected dispatch xs = scrollWhen true lbl selected dispatch xs


    /// A filter select that the user types into instead of scrolling, for a long list.
    let typedWhen enabled lbl selected dispatch xs =
        PickField.View
            {|
                label = lbl
                options = xs |> Array.map (fun s -> s, s)
                selected = selected
                onChange = dispatch
                clearable = true
                isLoading = false
                enabled = enabled
                shape = PickField.Shape.Type
            |}


    /// The typed filter select that can always be used.
    let typed lbl selected dispatch xs = typedWhen true lbl selected dispatch xs


    /// A filter, enabled or not, scrolled on a small screen and typed into on a large one.
    let responsiveWhen enabled isMobile lbl selected dispatch xs =
        if isMobile then
            xs |> Array.map (fun s -> s, s) |> scrollWhen enabled lbl selected dispatch
        else
            xs |> typedWhen enabled lbl selected dispatch


    /// A filter that can always be used, scrolled on a small screen and typed into on a large one.
    let responsive isMobile lbl selected dispatch xs = responsiveWhen true isMobile lbl selected dispatch xs
