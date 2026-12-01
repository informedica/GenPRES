namespace Components


/// Shows the page menu in a drawer: a temporary drawer on a mobile screen and a persistent drawer on a wide screen.
module SideMenu =


    open Fable.Core


    let drawerWidth = 240


    [<JSX.Component>]
    let View
        (props:
            {|
                anchor: string
                isOpen: bool
                isMobile: bool
                toggle: unit -> unit
                menuClick: string -> unit
                items: (JSX.Element option * string * bool * string option * bool)[]
            |})
        =

        let menu =
            {|
                updateSelected = props.menuClick
                items = props.items
            |}
            |> SelectableList.View

        if props.isMobile then
            let drawerSlotProps = {| paper = {| sx = {| width = drawerWidth |} |} |}

            JSX.jsx
                $"""
            import Drawer from '@mui/material/Drawer';

            <div>
                <Drawer
                    anchor={props.anchor}
                    open={props.isOpen}
                    onClose={props.toggle}
                    slotProps={drawerSlotProps}
                >
                {menu}
                </Drawer>
            </div>
            """
        else
            let sxDrawer =
                {|
                    width = drawerWidth
                    flexShrink = 0
                |}

            let drawerSlotProps =
                {|
                    paper =
                        {|
                            sx =
                                {|
                                    width = drawerWidth
                                    boxSizing = "border-box"
                                    top = "64px"
                                |}
                        |}
                |}

            JSX.jsx
                $"""
            import Drawer from '@mui/material/Drawer';

            <Drawer
                variant="persistent"
                anchor={props.anchor}
                sx={sxDrawer}
                slotProps={drawerSlotProps}
                open={props.isOpen}
            >
            {menu}
            </Drawer>
            """
