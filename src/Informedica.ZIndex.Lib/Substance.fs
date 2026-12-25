namespace Informedica.ZIndex.Lib


/// Creates the substances from the G-Standaard substance names, or reads the substances from the cache file when the
/// cache file exists.
module Substance =

    open Informedica.Utils.Lib.BCL
    open Informedica.Utils.Lib
    open ConsoleWriter.NewLineNoTime

    /// <summary>
    /// Create a Substance
    /// </summary>
    let create id pk nm ms mr fm un ds =
        {
            Id = id
            Pk = pk
            Name = nm
            Mole = ms
            MoleReal = mr
            Formula = fm
            Unit = un
            Density = ds
        }


    /// <summary>
    /// Write a Substance array to a cache file
    /// </summary>
    /// <param name="sbs"></param>
    let cache (sbs: Substance[]) =
        let useDemo = FilePath.useDemo ()
        Json.cache (FilePath.substanceCache useDemo) sbs


    /// <summary>
    /// Parse the Zinc index file to create a Substance array
    /// </summary>
    let parse () =
        Zindex.BST750T.records ()
        |> Array.filter (fun r -> r.MUTKOD <> 1)
        |> Array.map (fun r ->
            let un =
                match r.GNVOOR |> Int32.tryParse with
                | Some i -> Names.getThes i Names.GenericUnit Names.Fifty
                | None -> r.GNVOOR

            create r.GNGNK r.GNNKPK r.GNGNAM r.GNMOLE r.GNMOLS r.GNFORM un r.GNSGEW
        )


    let _get _ =
        let useDemo = FilePath.useDemo ()

        fun () ->
            let p = FilePath.substanceCache useDemo |> FilePath.uploadedOr

            if p |> File.exists then
                p |> Json.getCache
            else
                writeInfoMessage $"No {p}, creating Substance"

                let substs = parse ()

                writeInfoMessage $"Created {substs |> Array.length} Substances"

                substs |> Json.cache p
                substs
        |> StopWatch.clockFunc "read Substances"


    /// <summary>
    /// Get the Substance array
    /// </summary>
    /// <remarks>
    /// This is a memoized function
    /// </remarks>
    let get: unit -> Substance[] = Memoization.memoize _get


    /// <summary>
    /// Load the Substance array
    /// </summary>
    let load () = get () |> ignore
