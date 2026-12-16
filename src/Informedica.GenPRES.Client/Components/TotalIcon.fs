namespace Components


/// The icon of a total of volume, energy or a macronutrient. The other totals have no icon.
module TotalIcon =

    open Fable.Core
    open Feliz

    open Informedica.GenPRES.Shared.Types


    /// The size in pixels of a total icon.
    let size = 18


    let iconSx =
        {|
            fontSize = size
            color = "primary.light"
        |}


    /// The icon of the total of the item; None for a total without an icon. The icon is hidden from a screen reader,
    /// because the label of the total shows next to it.
    let ofItem item =
        match item with
        | TotalItem.Volume ->
            JSX.jsx
                $"""
            import WaterDropIcon from '@mui/icons-material/WaterDrop';
            <WaterDropIcon aria-hidden="true" sx={iconSx} />
            """
            |> Some
        | TotalItem.Energy ->
            JSX.jsx
                $"""
            import BoltIcon from '@mui/icons-material/Bolt';
            <BoltIcon aria-hidden="true" sx={iconSx} />
            """
            |> Some
        | TotalItem.Carbohydrate ->
            JSX.jsx
                $"""
            import GrainIcon from '@mui/icons-material/Grain';
            <GrainIcon aria-hidden="true" sx={iconSx} />
            """
            |> Some
        | TotalItem.Protein ->
            JSX.jsx
                $"""
            import EggAltIcon from '@mui/icons-material/EggAlt';
            <EggAltIcon aria-hidden="true" sx={iconSx} />
            """
            |> Some
        | TotalItem.Fat ->
            JSX.jsx
                $"""
            import OilBarrelIcon from '@mui/icons-material/OilBarrel';
            <OilBarrelIcon aria-hidden="true" sx={iconSx} />
            """
            |> Some
        | _ -> None
