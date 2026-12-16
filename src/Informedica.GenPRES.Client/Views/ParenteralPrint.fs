namespace Views


#nowarn "1104"

/// Shows the parenteral nutrition orders of the plan as a print sheet, with the components, volume and administration
/// per order and the intake totals, with a line that names the totals checked against a custom norm.
module ParenteralPrint =

    open Informedica.GenPRES.Client.Core.Models
    open Informedica.GenPRES.Client.Core.StateMachines

    open Fable.Core
    open Fable.Core.JsInterop
    open Fable.React
    open Feliz
    open Informedica.GenPRES.Shared
    open Informedica.GenPRES.Shared.Types
    open Informedica.GenPRES.Shared.Models
    open Informedica.GenPRES.Shared.Models.Order
    open Elmish
    open Utils
    open FSharp.Core
    open OrderPlanMachine
    open NutritionSlot


    let private boldCellSx = {| fontWeight = "bold" |}


    let private customNoticeSx = {| marginBottom = 1 |}


    let private administrationBoxSx =
        {|
            display = "flex"
            gap = 3
            marginTop = 2
        |}


    /// Shows the orders of the plan as a print sheet: per order the volume and the dose per kg of each
    /// component, the total volume, the rate and the time or, for a discontinuous order, the frequency and the
    /// quantity per dose, then the intake totals. The caller chooses the orders. An order without a single
    /// scenario shows as not configured. The caller gives the title of the dialog, the header of the section, the
    /// labels of the icons of the totals and the start of the line that names the totals with a custom norm in the
    /// user's language. The other labels are looked up with getTerm.
    [<JSX.Component>]
    let View
        (props:
            {|
                plan: OrderPlan
                onClose: unit -> unit
                title: string
                header: string
                stateLabels: Components.TotalStateIcon.Labels
                normAdjustedFor: string
                getTerm: string -> Terms -> string
            |})
        =
        let getTerm = props.getTerm
        let printLabels = Global.printLabels getTerm
        let notConfigured = Terms.``Not Configured`` |> getTerm "not configured"
        let pumpRateLabel = Terms.``Print Pump Rate`` |> getTerm "Pump rate"
        let runTimeLabel = Terms.``Print Run Time`` |> getTerm "Run time"
        let frequencyLabel = Terms.``Order Plan Frequency`` |> getTerm "Frequency"
        let doseLabel = Terms.``Print Dose`` |> getTerm "Dose"
        let componentLabel = Terms.``Nutrition Component`` |> getTerm "Component"
        let volumeLabel = Terms.``Print Volume`` |> getTerm "Volume"
        let dosePerKgLabel = Terms.``Print Dose Per Kg`` |> getTerm "Dose/kg"
        let totalVolumeLabel = Terms.``Print Total Volume`` |> getTerm "Total volume"
        let totalsLabel = Terms.``Print Totals`` |> getTerm "Totals"
        let weightKg = ViewHelpers.PrintView.patientWeight printLabels.unknown (props.plan.PatientData |> Some)

        let tableSx =
            {|
                tableLayout = "fixed"
                width = "100%"
            |}

        let contextSections =
            props.plan.OrderContexts
            |> Array.map (fun nc ->
                let scenario = nc.Scenarios |> Array.tryExactlyOne
                let label = OrderContextText.label nc

                match scenario with
                | None ->
                    let mb2Sx = {| marginBottom = 2 |}

                    let header =
                        ViewHelpers.PrintView.SectionHeader
                            {|
                                label = label
                                marginBottom = 0
                            |}

                    JSX.jsx
                        $"""
                    import Box from '@mui/material/Box';
                    import Typography from '@mui/material/Typography';

                    <Box key={nc.Id} sx={mb2Sx}>
                        {header}
                        <Typography variant="body2" color="text.secondary">
                            {notConfigured}
                        </Typography>
                    </Box>
                    """
                | Some sc ->
                    let ord = sc.Order
                    let orderableName = ord.Orderable.Name

                    let componentRows =
                        ord.Orderable.Components
                        |> Array.map (fun cmp ->
                            let cmpQty = cmp.OrderableQuantity |> OrderDisplay.OrderVariable.displayString
                            let fixPrec2 = Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision 2

                            let doseAdj =
                                cmp.Dose.QuantityAdjust
                                |> OrderDisplay.OrderVariable.displayStringFormatted fixPrec2

                            JSX.jsx
                                $"""
                            import TableRow from '@mui/material/TableRow';
                            import TableCell from '@mui/material/TableCell';

                            <TableRow key={cmp.Name}>
                                <TableCell colSpan={2}>{cmp.Name}</TableCell>
                                <TableCell align="right"><strong>{cmpQty}</strong></TableCell>
                                <TableCell align="right">{doseAdj}</TableCell>
                            </TableRow>
                            """
                        )

                    let totalVolume = ord.Orderable.OrderableQuantity |> OrderDisplay.OrderVariable.displayString

                    // A continuous or timed order shows its pump rate and run time, a discontinuous order such as
                    // a discontinuous flush its frequency and the quantity per dose.
                    let administrationDisplay =
                        if ord.Schedule.IsContinuous || ord.Schedule.IsTimed then
                            let rate = ord.Orderable.Dose.Rate |> OrderDisplay.OrderVariable.displayString
                            let fixPrec2 = Decimal.toStringNumberNLWithoutTrailingZerosFixPrecision 2
                            let time = ord.Schedule.Time |> OrderDisplay.OrderVariable.displayStringFormatted fixPrec2

                            JSX.jsx
                                $"""
                            import Typography from '@mui/material/Typography';
                            import Box from '@mui/material/Box';

                            <Box sx={administrationBoxSx}>
                                <Typography variant="body2">
                                    {pumpRateLabel}: <strong>{rate}</strong>
                                </Typography>
                                <Typography variant="body2">
                                    {runTimeLabel}: <strong>{time}</strong>
                                </Typography>
                            </Box>
                            """
                        else if ord.Schedule.IsDiscontinuous then
                            let frequency = ord.Schedule.Frequency |> OrderDisplay.OrderVariable.displayString
                            let doseQuantity = ord.Orderable.Dose.Quantity |> OrderDisplay.OrderVariable.displayString

                            JSX.jsx
                                $"""
                            import Typography from '@mui/material/Typography';
                            import Box from '@mui/material/Box';

                            <Box sx={administrationBoxSx}>
                                <Typography variant="body2">
                                    {frequencyLabel}: <strong>{frequency}</strong>
                                </Typography>
                                <Typography variant="body2">
                                    {doseLabel}: <strong>{doseQuantity}</strong>
                                </Typography>
                            </Box>
                            """
                        else
                            null

                    let header =
                        ViewHelpers.PrintView.SectionHeader
                            {|
                                label = $"%s{label} - %s{orderableName}"
                                marginBottom = 1
                            |}

                    JSX.jsx
                        $"""
                    import Box from '@mui/material/Box';
                    import Table from '@mui/material/Table';
                    import TableBody from '@mui/material/TableBody';
                    import TableRow from '@mui/material/TableRow';
                    import TableCell from '@mui/material/TableCell';
                    import TableHead from '@mui/material/TableHead';

                    <Box key={nc.Id} sx={ {| marginBottom = 3 |} }>
                        {header}
                        <Table size="small" sx={tableSx}>
                            <TableHead>
                                <TableRow>
                                    <TableCell colSpan={2}><strong>{componentLabel}</strong></TableCell>
                                    <TableCell align="right"><strong>{volumeLabel}</strong></TableCell>
                                    <TableCell align="right"><strong>{dosePerKgLabel}</strong></TableCell>
                                </TableRow>
                            </TableHead>
                            <TableBody>
                                {componentRows |> unbox<seq<ReactElement>> |> React.Fragment}
                                <TableRow>
                                    <TableCell colSpan={2} sx={boldCellSx}>{totalVolumeLabel}</TableCell>
                                    <TableCell align="right" sx={boldCellSx}>{totalVolume}</TableCell>
                                    <TableCell />
                                </TableRow>
                            </TableBody>
                        </Table>
                        {administrationDisplay}
                    </Box>
                    """
            )

        let totalsSection =
            let intake = props.plan.Totals
            let rows = TotalsDisplay.intakeRows

            let activeRows =
                rows
                |> Array.filter (fun cells ->
                    let name = cells |> Array.head
                    TotalsDisplay.substanceValue intake name |> Array.isEmpty |> not
                )

            let totalsRows =
                activeRows
                |> Array.map (fun cells ->
                    let name = cells[0]
                    let unit =
                        name
                        |> TotalsDisplay.substanceToTotal intake
                        |> Option.map _.Unit
                        |> Option.defaultValue ""

                    let text items = items |> Array.map ViewHelpers.textItemText |> String.concat " "

                    let value = TotalsDisplay.substanceValue intake name |> text

                    let normal =
                        match TotalsDisplay.substanceNorm intake name |> text with
                        | "" -> ""
                        | s -> s + " " + unit

                    let icon =
                        Components.TotalStateIcon.View
                            {|
                                state = TotalsDisplay.substanceState intake name
                                labels = props.stateLabels
                            |}

                    JSX.jsx
                        $"""
                    import TableRow from '@mui/material/TableRow';
                    import TableCell from '@mui/material/TableCell';

                    <TableRow key={name}>
                        <TableCell colSpan={2}>{name}</TableCell>
                        <TableCell align="right">{value} {icon}</TableCell>
                        <TableCell align="right">{normal}</TableCell>
                    </TableRow>
                    """
                )

            // the totals shown that were checked against a custom norm, so a custom norm is not overlooked on paper
            let customNotice =
                let custom = activeRows |> TotalsDisplay.customSubstances intake

                if custom |> Array.isEmpty then
                    null
                else
                    let names = custom |> String.concat ", "

                    JSX.jsx
                        $"""
                    import Typography from '@mui/material/Typography';

                    <Typography variant="body2" sx={customNoticeSx}>
                        {props.normAdjustedFor}: <strong>{names}</strong>
                    </Typography>
                    """

            if activeRows.Length = 0 then
                null
            else
                let header =
                    ViewHelpers.PrintView.SectionHeader
                        {|
                            label = totalsLabel
                            marginBottom = 1
                        |}

                JSX.jsx
                    $"""
                import Box from '@mui/material/Box';
                import Table from '@mui/material/Table';
                import TableBody from '@mui/material/TableBody';

                <Box sx={ {| marginTop = 2 |} }>
                    {header}
                    {customNotice}
                    <Table size="small" sx={tableSx}>
                        <TableBody>
                            {totalsRows |> unbox<seq<ReactElement>> |> React.Fragment}
                        </TableBody>
                    </Table>
                </Box>
                """

        let printContent =
            let header =
                ViewHelpers.PrintView.SectionHeader
                    {|
                        label = props.header
                        marginBottom = 2
                    |}

            JSX.jsx
                $"""
            import React from 'react';

            <React.Fragment>
                {header}
                {ViewHelpers.PrintView.PatientHeader
                     {|
                         weightKg = weightKg
                         labels = printLabels
                     |}}
                {contextSections |> unbox<seq<ReactElement>> |> React.Fragment}
                {totalsSection}
                {ViewHelpers.PrintView.PatientSignature {| label = printLabels.signature |}}
            </React.Fragment>
            """
            |> toReact

        ViewHelpers.PrintView.PrintDialog
            {|
                isOpen = true
                onClose = props.onClose
                title = props.title
                children = printContent
            |}
