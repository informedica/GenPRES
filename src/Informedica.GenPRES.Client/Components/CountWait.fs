namespace Components


/// Renders a control that waits while a quantity field counts its step clicks. The component reads the counting
/// state for the control, so a count that starts or ends renders the control again and not the view around it.
module CountWait =


    open Fable.Core
    open Feliz


    /// The props of a control that waits for a count: whether the control waits for another reason, and the function
    /// that renders the control, given whether it waits.
    type Props =
        {|
            waits: bool
            control: bool -> JSX.Element
        |}


    /// Renders the control, which waits while waits is true or while a quantity field counts its step clicks.
    [<JSX.Component>]
    let View (props: Props) =
        let counting = React.useContext Global.counting
        props.control (props.waits || counting.Counting)
