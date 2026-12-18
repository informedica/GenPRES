namespace Components


#nowarn "1104"

/// Holds the print components: the section header, the patient header, the signature line and the full screen print
/// dialog.
module PrintView =


    open System
    open Fable.Core
    open Feliz


    let appBarSx = {| ``@media print`` = {| display = "none" |} |}


    let printSx =
        {|
            padding = 3
            ``@media print`` = {| padding = 1 |}
        |}


    let headerCellSx =
        {|
            fontWeight = "bold"
            borderBottom = "none"
            paddingY = "2px"
            width = "25%"
        |}


    let valueCellSx =
        {|
            borderBottom = "1px dotted #ccc"
            paddingY = "2px"
            width = "25%"
        |}


    /// The heading of a section on paper: bold on a light band.
    [<JSX.Component>]
    let SectionHeader
        (props:
            {|
                label: string
                marginBottom: int
            |})
        =
        let headerSx =
            {|
                fontWeight = "bold"
                backgroundColor = "#f5f5f5"
                padding = "4px 8px"
                borderRadius = 1
                marginBottom = props.marginBottom
            |}

        JSX.jsx
            $"""
        import Typography from '@mui/material/Typography';

        <Typography variant="subtitle1" sx={headerSx}>
            {props.label}
        </Typography>
        """


    /// The patient table at the top of a printed page: today's date and the weight filled in, the other fields
    /// left blank to write on.
    [<JSX.Component>]
    let PatientHeader
        (props:
            {|
                weightKg: string
                labels: Global.PrintLabels
            |})
        =
        let labels = props.labels

        let currentDate =
            let dt = DateTime.Now
            let pad (n: int) = if n < 10 then $"0{n}" else $"{n}"
            $"{pad dt.Day} - {pad dt.Month} - {dt.Year}"

        let patientTableSx =
            {|
                tableLayout = "fixed"
                width = "100%"
                marginBottom = 3
            |}

        JSX.jsx
            $"""
        import Table from '@mui/material/Table';
        import TableBody from '@mui/material/TableBody';
        import TableRow from '@mui/material/TableRow';
        import TableCell from '@mui/material/TableCell';

        <Table size="small" sx={patientTableSx}>
            <TableBody>
                <TableRow>
                    <TableCell sx={headerCellSx}>{labels.date}</TableCell>
                    <TableCell sx={valueCellSx}>{currentDate}</TableCell>
                    <TableCell sx={headerCellSx}>{labels.patientNumber}</TableCell>
                    <TableCell sx={valueCellSx}></TableCell>
                </TableRow>
                <TableRow>
                    <TableCell sx={headerCellSx}>{labels.department}</TableCell>
                    <TableCell sx={valueCellSx}></TableCell>
                    <TableCell sx={headerCellSx}>{labels.name}</TableCell>
                    <TableCell sx={valueCellSx}></TableCell>
                </TableRow>
                <TableRow>
                    <TableCell sx={headerCellSx}>{labels.bed}</TableCell>
                    <TableCell sx={valueCellSx}></TableCell>
                    <TableCell sx={headerCellSx}>{labels.birthDate}</TableCell>
                    <TableCell sx={valueCellSx}></TableCell>
                </TableRow>
                <TableRow>
                    <TableCell sx={headerCellSx}>{labels.physician}</TableCell>
                    <TableCell sx={valueCellSx}></TableCell>
                    <TableCell sx={headerCellSx}>{labels.weight}</TableCell>
                    <TableCell sx={valueCellSx}>{props.weightKg}</TableCell>
                </TableRow>
                <TableRow>
                    <TableCell sx={headerCellSx}>{labels.pager}</TableCell>
                    <TableCell sx={valueCellSx}></TableCell>
                    <TableCell sx={headerCellSx}></TableCell>
                    <TableCell sx={valueCellSx}></TableCell>
                </TableRow>
            </TableBody>
        </Table>
        """


    /// The signature line at the bottom of a printed page.
    [<JSX.Component>]
    let PatientSignature (props: {| label: string |}) =
        let signatureSx =
            {|
                marginTop = 4
                borderTop = "1px solid #ccc"
                paddingTop = 2
            |}

        JSX.jsx
            $"""
        import Box from '@mui/material/Box';
        import Typography from '@mui/material/Typography';

        <Box sx={signatureSx}>
            <Typography variant="body2">{props.label}</Typography>
        </Box>
        """


    /// A full screen dialog that shows the children as the page to print, with a print button and a close button.
    [<JSX.Component>]
    let PrintDialog
        (props:
            {|
                isOpen: bool
                onClose: unit -> unit
                title: string
                children: ReactElement
            |})
        =
        let handlePrint = fun _ -> Browser.Dom.window.print ()

        let isOpen = props.isOpen

        let titleSx =
            {|
                marginLeft = 2
                flex = 1
            |}

        JSX.jsx
            $"""
        import Dialog from '@mui/material/Dialog';
        import AppBar from '@mui/material/AppBar';
        import Toolbar from '@mui/material/Toolbar';
        import IconButton from '@mui/material/IconButton';
        import Button from '@mui/material/Button';
        import Typography from '@mui/material/Typography';
        import Box from '@mui/material/Box';
        import CloseIcon from '@mui/icons-material/Close';
        import PrintIcon from '@mui/icons-material/Print';

        <Dialog fullScreen open={isOpen} onClose={fun _ -> props.onClose ()}>
                <AppBar sx={appBarSx} position="static">
                    <Toolbar>
                        <IconButton edge="start" color="inherit" onClick={fun _ -> props.onClose ()} aria-label="close">
                            <CloseIcon />
                        </IconButton>
                        <Typography sx={titleSx} variant="h6" component="div">
                            {props.title}
                        </Typography>
                        <Button color="inherit" onClick={handlePrint} startIcon={{ <PrintIcon /> }}>
                            Print
                        </Button>
                    </Toolbar>
                </AppBar>
                <Box sx={printSx}>
                    {props.children}
                </Box>
            </Dialog>
            """
