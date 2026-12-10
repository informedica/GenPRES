namespace Informedica.GenUnits.Lib

open Informedica.Utils.Lib.BCL


/// Parses text to a Unit and appends the group of a unit to the text of the unit. The parse gives None for blank text,
/// for a blank part and for more than three parts separated by a slash, and raises a FormatException for a unit with a
/// factor of 0 or for text that does not parse and names a group other than General. Other text that does not parse
/// becomes a General unit.
module UnitsParse =

    open Informedica.Utils.Lib
    open FParsec
    open Units
    open Combine

    /// Whether every group named between square brackets in the text is General, also when no group is named.
    let groupIsGeneralOrNone s =
        let xs = (String.regex "[^\[\]]+(?=\])").Matches(s)
        xs |> Seq.map _.Value |> Seq.forall (String.equalsCapInsens "general")


    /// Whether a unit, or a part of a combined unit, has a factor of 0, as in 0 IU/ml.
    let rec hasZeroFactor u =
        match u with
        | CombiUnit(u1, _, u2) -> u1 |> hasZeroFactor || u2 |> hasZeroFactor
        | _ -> u |> getUnitValue |> Option.exists ((=) 0N)


    /// <summary>
    /// Creates a Unit from a string s, if possible,
    /// otherwise returns None. Note will take care of
    /// the n value of a unit! So, for example, the unit
    /// 36 hours can be parsed correctly.
    /// A unit with a factor of 0 cannot convert a value, so it raises a FormatException.
    /// </summary>
    /// <example>
    /// fromString "36 hours" = Some (Time (Hour 36N))
    /// </example>
    let fromString s =
        if s |> String.isNullOrWhiteSpace then
            None
        else
            s
            |> String.split "/"
            |> function
                | us when us |> List.length >= 1 && (us |> List.length <= 3) ->
                    us
                    |> List.map (fun s ->
                        // need to replace nan as this otherwise will be a float
                        // NOTE: raw substring replace; a name containing "nan" would be mangled.
                        let s = s |> String.replace "nan" "nnn"

                        match s |> run Parser.parseUnit with
                        | Success(u, _, _) when u |> hasZeroFactor ->
                            raise (System.FormatException $"unit {s} has a factor of 0")
                        | Success(u, _, _) -> Some u
                        | Failure _ ->
                            if s |> String.isNullOrWhiteSpace then
                                None
                            else
                                if s |> groupIsGeneralOrNone |> not then
                                    raise (System.FormatException $"invalid unit group {s}")

                                s |> String.removeBrackets |> Units.General.general |> Some
                    )
                    |> List.sequenceOption
                    |> Option.map (List.reduce (fun u1 u2 -> u1 |> per u2))
                | _ -> None


    /// Append a group to a string that represents a unit
    /// Example: stringWithGroup "mg" = "mg[Mass]"
    let stringWithGroup u =
        UnitDetails.units
        |> List.filter (fun ud -> ud.Group <> Group.WeightGroup)
        |> List.tryFind (fun ud ->
            [ ud.Abbreviation.Dut; ud.Abbreviation.Eng; ud.Name.Dut; ud.Name.Eng ]
            |> List.append ud.Synonyms
            |> List.exists (String.equalsCapInsens (u |> String.replaceNumbers ""))
        )
        |> function
            | Some ud -> ud.Group |> Group.toString
            | None -> "General"
        |> sprintf "%s[%s]" u
