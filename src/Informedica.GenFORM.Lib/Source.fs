namespace Informedica.GenForm.Lib


/// Declares the type of a Kinderformularium entry and the type of a link provider, converts a source to text, finds the
/// Kinderformularium entry of a generic for a route, and builds the Markdown link to the Kinderformularium or the
/// Farmacotherapeutisch Kompas for a generic.
module Source =

    open System.Text.RegularExpressions
    open Informedica.Utils.Lib.BCL


    /// One Nederlands Kinder Formularium (NKF) entry: the generic name and the id its URL is built from.
    type NKFMedication =
        {
            /// The generic name as the NKF writes it, trimmed and in lower case, with the generics of a
            /// combination joined by "+".
            Generic: string
            /// The NKF id, the first path segment of the medication URL.
            Id: string
        }


    /// Returns the external formulary link for a source, the route of the rule and a generic label, or None when
    /// there is none. A function type, so DoseRule.Print stays pure and the resources load the NKF index.
    type LinkProvider = Source -> string -> GenericLabel -> string option


    let toString =
        function
        | Identified s -> s
        | Other s -> s


    let identified = Identified

    let other = Other


    /// Returns the name of a source as the formulary writes it: Kinderformularium for NKF, Farmacotherapeutisch
    /// Kompas for FTK, Lokaal for an empty source, and the text of any other source.
    let name source =
        match source |> toString with
        | "NKF" -> "Kinderformularium"
        | "FTK" -> "Farmacotherapeutisch Kompas"
        | s when s |> String.isNullOrWhiteSpace -> "Lokaal"
        | s -> s


    /// Returns the NKF name with the generics of a combination joined by "/" instead of "+".
    let nkfGeneric name =
        name |> String.split "+" |> List.map String.trim |> String.concat "/"


    /// Returns the NKF name without the parts in parentheses, as "adrenaline" for "adrenaline (epinefrine)".
    let nkfBaseName name =
        Regex.Replace(Regex.Replace(name, @"\([^()]*\)", " "), @"\s+", " ")
        |> String.trim
        |> nkfGeneric


    /// Returns the words in the parentheses of an NKF name, as oraal, en and intraveneus for
    /// "aciclovir (oraal en intraveneus)".
    let nkfAdditionWords name =
        Regex.Matches(name, @"\(([^()]*)\)")
        |> Seq.collect (fun m -> Regex.Split(m.Groups[1].Value, @"[^\p{L}]+"))
        |> Seq.filter String.notEmpty
        |> Set.ofSeq


    /// Returns the NKF entry of the generic name: the entry with the generic as its whole name, else the single
    /// entry with the generic as its name without the parts in parentheses when its parentheses name no route of
    /// routeWords, else the single one of those entries that has the route as a word in its parentheses. Returns
    /// None when no single entry is found.
    let tryFindNKFMedication routeWords (meds: NKFMedication list) route gen =
        let route = route |> String.toLower
        let hasRoute = nkfAdditionWords >> Set.contains route

        match meds |> List.filter (_.Generic >> nkfGeneric >> String.equalsCapInsens gen) with
        | m :: _ -> Some m
        | [] ->
            match meds |> List.filter (_.Generic >> nkfBaseName >> String.equalsCapInsens gen) with
            | [ m ] when m.Generic |> nkfAdditionWords |> Set.intersect routeWords |> Set.isEmpty -> Some m
            | ms ->
                match ms |> List.filter (_.Generic >> hasRoute) with
                | [ m ] -> Some m
                | _ -> None


    /// Returns the Markdown link for the source NKF or FTK, the route of the rule and the generic label, with the
    /// name of the source as the text, or None for another source or a generic without a link. Only the NKF link
    /// reads routeWords, meds and the route, so an empty list, used when the NKF index could not be fetched, loses
    /// only the NKF links.
    let getLink routeWords (meds: NKFMedication list) source route gen : string option =
        // The generic name without a brand or form, as in "glycopyrronium (Sialanar)", because the
        // NKF index and the Farmacotherapeutisch Kompas page names use the generic name only.
        let gen = gen |> GenericLabel.genericName
        let src = source |> toString
        let slug = gen |> String.replace "/" "-"

        match src with
        | _ when src = "NKF" ->
            gen
            |> tryFindNKFMedication routeWords meds route
            |> Option.map (fun m ->
                $"[%s{source |> name}](https://www.kinderformularium.nl/geneesmiddel/%s{m.Id}/%s{slug})"
            )
        | _ when src = "FTK" ->
            // The Farmacotherapeutisch Kompas places each page under the first letter of the lower case
            // generic name, as in .../preparaatteksten/p/paracetamol. An empty generic name has no page.
            let slug = slug |> String.toLower

            if slug |> String.isNullOrWhiteSpace then
                None
            else
                $"[%s{source |> name}](https://www.farmacotherapeutischkompas.nl/bladeren/preparaatteksten/%c{slug[0]}/%s{slug}#doseringen)"
                |> Some
        | _ -> None


    /// A link provider that never finds a link, for scripts and tests without external links. The
    /// resources use getLink with an empty index instead when the NKF fetch fails, which keeps the FTK links.
    let noLinks: LinkProvider = fun _ _ _ -> None
