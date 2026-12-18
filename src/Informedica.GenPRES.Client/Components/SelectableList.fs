namespace Components


/// Shows a list of items, each with an optional icon and a selected state, and passes the text of a clicked item to the
/// caller.
module SelectableList =


    open Fable.Core


    [<JSX.Component>]
    let View
        (props:
            {|
                updateSelected: string -> unit
                items: (JSX.Element option * string * bool * string option * bool)[]
            |})
        =
        // The click calls the latest callback, so an item does not depend on the callback and renders again only when
        // its own icon, text, selection, color or disabled state changes.
        let updateSelected = Memo.useStableFn props.updateSelected

        let items =
            props.items
            |> Array.mapi (fun i (el, text, selected, bgColor, disabled) ->
                let item =
                    Memo.View
                        [ [| box el; box text; box selected; box bgColor; box disabled |] ]
                        (fun () ->
                            let icon =
                                match el with
                                | None -> null
                                | Some el ->
                                    JSX.jsx
                                        $"""
                                    import ListItemIcon from '@mui/material/ListItemIcon';
                                    <ListItemIcon>{el}</ListItemIcon>
                                    """

                            let sxListItem =
                                match bgColor with
                                | Some color -> {| backgroundColor = color |}
                                | None -> {| backgroundColor = "inherit" |}

                            JSX.jsx
                                $"""
                            import React from 'react';
                            import Divider from '@mui/material/Divider';
                            import ListItem from '@mui/material/ListItem';
                            import ListItemButton from '@mui/material/ListItemButton';
                            import ListItemText from '@mui/material/ListItemText';

                            <React.Fragment>
                                <ListItem value={text} sx={sxListItem} >
                                    {icon}
                                    <ListItemButton selected={selected} disabled={disabled} onClick={fun _ -> text |> updateSelected}>
                                    <ListItemText primary={text} />
                                    </ListItemButton>
                                </ListItem>
                                <Divider></Divider>
                            </React.Fragment>
                            """
                        )

                JSX.jsx
                    $"""
                import React from 'react';
                <React.Fragment key={i} >{item}</React.Fragment>
                """
            )

        JSX.jsx
            $"""
        import List from '@mui/material/List';

        <List>
            {items}
        </List>
        """
