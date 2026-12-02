// This reads the files that determine which components a release SBOM may list, compares the SBOM with them, and
// finds the authors of its packages in the package metadata.
//
// Most functions accept parsed JSON or lines of text, so SbomComponentsTests.fsx can test them with small samples. The
// functions that read package metadata from disk (nugetAuthors, npmAuthors, readJson) take the folders to read from,
// so the tests can point them at temporary folders. SbomComponents.fsx contains the command line that stages input
// for sbom-tool, adds the authors to its output and verifies it.

open System
open System.IO
open System.Text.Json
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open System.Xml
open System.Xml.Linq


/// Raises a FormatException when an input file does not have the shape this script expects.
let formatError message = raise (FormatException(message: string))


/// A package identified by its name and version.
type PackageId = { Name: string; Version: string }


module PackageId =

    /// Creates a package identity from a name and version, preserving the name's original casing.
    let create name version = { Name = name; Version = version }

    /// Returns a package name in lowercase, as NuGet compares package names without regard to case.
    let normalizeName (name: string) = name.ToLowerInvariant()

    /// Returns the identity with its name in lowercase so packages from two sources can be compared.
    let normalize id =
        { id with
            Name = normalizeName id.Name
        }


/// Describes the kind of library represented by an entry in deps.json.
[<RequireQualifiedAccess>]
type LibraryKind =
    /// The library is a project in the solution.
    | Project
    /// The library is a NuGet package.
    | Package
    /// The library has another type, recorded as written.
    | Other of string


/// Represents a library entry in deps.json.
type Library = { Id: PackageId; Kind: LibraryKind }


/// Represents a package in paket.lock and the Paket group it belongs to.
type PaketEntry = { Group: string; PackageName: string }


/// Represents a package in package-lock.json and whether npm marks it as development-only.
type NpmEntry = { Package: PackageId; IsDev: bool }


/// Identifies the package ecosystem named by a package URL in an SBOM.
[<RequireQualifiedAccess>]
type Ecosystem =
    | Nuget
    | Npm
    /// The package URL names another ecosystem, recorded as written.
    | Other of string


/// Represents an SBOM package and the ecosystem named by its package URL.
type SpdxPackage = { Ecosystem: Ecosystem; Component: PackageId }


/// Reports how an SBOM differs from the software included in a release.
type ScopeReport =
    {
        /// NuGet packages in the server's deps.json that the SBOM does not list.
        Missing: Set<PackageId>
        /// NuGet packages listed in the SBOM that appear only in Paket groups that do not ship.
        LeakedNuget: Set<PackageId>
        /// npm packages listed in the SBOM that the client lockfile marks as development-only.
        LeakedNpm: Set<PackageId>
    }


module ScopeReport =

    /// Returns true when the SBOM has no missing or leaked packages.
    let isClean report =
        Set.isEmpty report.Missing && Set.isEmpty report.LeakedNuget && Set.isEmpty report.LeakedNpm


/// Reads a JSON file and parses its contents.
let readJson (path: string) = JsonNode.Parse(File.ReadAllText path)


/// Returns a property when the JSON object contains it.
let tryProp (name: string) (node: JsonNode) = node[name] |> Option.ofObj


/// Returns a property of a JSON object or raises a FormatException when it is missing.
let prop name node =
    match tryProp name node with
    | Some value -> value
    | None -> formatError $"missing property %s{name}"


/// Returns the string value of a JSON object property.
let stringProp name node =
    node |> prop name |> (fun value -> value.GetValue<string>())


/// Returns true when an npm lockfile entry is marked as development-only.
let isDev node =
    node |> tryProp "dev" |> Option.exists (fun value -> value.GetValue<bool>())


/// Returns the library entries from parsed deps.json and raises a FormatException if a key is not a name and version.
let parseDeps deps =
    [
        for entry in (deps |> prop "libraries").AsObject() do
            match entry.Key.Split '/' with
            | [| name; version |] ->
                let kind =
                    match entry.Value |> stringProp "type" with
                    | "project" -> LibraryKind.Project
                    | "package" -> LibraryKind.Package
                    | other -> LibraryKind.Other other

                { Id = PackageId.create name version
                  Kind = kind }
            | _ -> formatError $"unexpected library key %s{entry.Key}"
    ]


/// Returns the package lines from paket.lock with their groups. Lines before the first group header belong to Main.
/// Package lines have four spaces of indentation, while dependency lines have more.
let parsePaketLock (lines: string seq) =
    let isGroupHeader (line: string) = line.StartsWith("GROUP ", StringComparison.Ordinal)

    let isPackageLine (line: string) =
        line.StartsWith("    ", StringComparison.Ordinal)
        && not (line.StartsWith("     ", StringComparison.Ordinal))

    lines
    |> Seq.scan
        (fun (group, _) (line: string) ->
            if isGroupHeader line then line.Substring(6).Trim(), None
            elif isPackageLine line then group, Some(line.Trim().Split(' ')[0])
            else group, None
        )
        ("Main", None)
    |> Seq.choose (fun (group, name) ->
        name
        |> Option.map (fun name ->
            { Group = group
              PackageName = name }
        )
    )
    |> Seq.toList


/// Returns packages from parsed package-lock.json, excluding the root entry. Each package includes its lockfile key
/// as its install path. A key without a node_modules segment raises a FormatException. Link entries without a version
/// have an empty version.
let parseLockfileEntries lockfile =
    let segment = "node_modules/"

    [
        for entry in (lockfile |> prop "packages").AsObject() do
            if entry.Key <> "" then
                match entry.Key.LastIndexOf(segment, StringComparison.Ordinal) with
                | -1 -> formatError $"lockfile key %s{entry.Key} has no node_modules segment"
                | at ->
                    let version =
                        entry.Value
                        |> tryProp "version"
                        |> Option.map (fun value -> value.GetValue<string>())
                        |> Option.defaultValue ""

                    entry.Key,
                    { Package = PackageId.create (entry.Key.Substring(at + segment.Length)) version
                      IsDev = isDev entry.Value }
    ]


/// Returns packages in the parsed package-lock.json, excluding the root entry. It raises a FormatException when a key
/// has no node_modules segment and uses an empty version for link entries without one.
let parseLockfile lockfile =
    lockfile |> parseLockfileEntries |> List.map snd


/// Returns each package's install path in package-lock.json, such as node_modules/a/node_modules/b, using the first
/// path when a package appears more than once.
let npmInstallPaths lockfile =
    lockfile
    |> parseLockfileEntries
    |> List.map (fun (path, entry) -> entry.Package, path)
    |> List.distinctBy fst
    |> Map.ofList


/// Removes entries marked as development-only and the root entry's devDependencies from parsed package-lock.json.
/// This lets an npm detector see only what the bundle can contain, and the function returns the number of entries removed.
let removeDevEntries lockfile =
    let packages = (lockfile |> prop "packages").AsObject()
    let devKeys = [ for entry in packages do if isDev entry.Value then entry.Key ]

    devKeys |> List.iter (fun key -> packages.Remove key |> ignore)

    packages
    |> tryProp ""
    |> Option.iter (fun root -> root.AsObject().Remove "devDependencies" |> ignore)

    devKeys.Length


/// Removes devDependencies from parsed package.json.
let removeDevDependencies manifest =
    (manifest: JsonNode).AsObject().Remove "devDependencies" |> ignore


/// Returns the ecosystem named by a package URL and raises a FormatException if the URL has no ecosystem.
let ecosystemOfLocator (locator: string) =
    match locator.Substring(4).Split('/', 2) with
    | [| "nuget"; _ |] -> Ecosystem.Nuget
    | [| "npm"; _ |] -> Ecosystem.Npm
    | [| other; _ |] -> Ecosystem.Other other
    | _ -> formatError $"package URL %s{locator} has no ecosystem"


/// Returns packages with a package URL from parsed SPDX and raises a FormatException if a package URL has no ecosystem.
let parseSpdx sbom =
    [
        for spdxPackage in (sbom |> prop "packages").AsArray() do
            match spdxPackage |> tryProp "externalRefs" with
            | None -> ()
            | Some refs ->
                for reference in refs.AsArray() do
                    let locator = reference |> stringProp "referenceLocator"

                    if
                        (reference |> stringProp "referenceType") = "purl"
                        && locator.StartsWith("pkg:", StringComparison.Ordinal)
                    then
                        { Ecosystem = ecosystemOfLocator locator
                          Component =
                            PackageId.create
                                (spdxPackage |> stringProp "name")
                                (spdxPackage |> stringProp "versionInfo") }
    ]


/// Compares the packages in an SBOM with the software included in a release. Shipping groups are the Paket groups
/// whose packages end up in the release. NuGet names compare without regard to case, while Paket packages compare by name only.
let checkScope shippingGroups libraries paketEntries npmEntries spdxPackages =
    let sbomIds ecosystem =
        spdxPackages
        |> List.filter (fun package -> package.Ecosystem = ecosystem)
        |> List.map (fun package -> PackageId.normalize package.Component)
        |> Set.ofList

    let sbomNuget = sbomIds Ecosystem.Nuget
    let sbomNpm = sbomIds Ecosystem.Npm

    let shipped =
        libraries
        |> List.filter (fun library -> library.Kind = LibraryKind.Package)
        |> List.map (fun library -> PackageId.normalize library.Id)
        |> Set.ofList

    let isShipping entry = Set.contains entry.Group shippingGroups

    let namesOf entries =
        entries
        |> List.map (fun entry -> PackageId.normalizeName entry.PackageName)
        |> Set.ofList

    let nonShippingOnly =
        Set.difference
            (paketEntries |> List.filter (isShipping >> not) |> namesOf)
            (paketEntries |> List.filter isShipping |> namesOf)

    let npmIds isDevEntry =
        npmEntries
        |> List.filter (fun entry -> entry.IsDev = isDevEntry)
        |> List.map (fun entry -> PackageId.normalize entry.Package)
        |> Set.ofList

    {
        Missing = Set.difference shipped sbomNuget
        LeakedNuget = sbomNuget |> Set.filter (fun id -> Set.contains id.Name nonShippingOnly)
        LeakedNpm = Set.intersect sbomNpm (Set.difference (npmIds true) (npmIds false))
    }


/// What setOriginators did to one NuGet or npm package.
type Enrichment =
    /// The package got its supplier and originator.
    | Written of SpdxPackage
    /// No author was found for the package, so its fields are as they were.
    | NoAuthor of SpdxPackage


/// Reports what setOriginators did to an SBOM.
type EnrichReport =
    {
        /// The NuGet and npm packages that got a supplier and an originator, in SBOM order.
        Enriched: SpdxPackage list
        /// The NuGet and npm packages for which no author was found, in SBOM order.
        Unresolved: SpdxPackage list
    }


/// Puts a text on one line: every run of white space and control characters becomes a single space.
let singleLine text =
    Regex.Replace(text, @"[\s\p{Cc}]+", " ").Trim()


/// Removes the parts of an author text between angle brackets and between parentheses, where package metadata puts an
/// email address and a url. A part that is not closed runs to the end of the text.
let withoutAddresses text =
    Regex.Replace(text, @"<[^>]*>?|\([^)]*\)?", " ")


/// Returns the name in an author text such as "Name <email> (url)" on one line. A text that is only an email address or
/// a url has no name, and the result is then None.
let authorName text =
    let name = text |> withoutAddresses |> singleLine

    let isAddress =
        not (name.Contains ' ')
        && (name.Contains '@'
            || name.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("www.", StringComparison.OrdinalIgnoreCase))

    if String.IsNullOrEmpty name || isAddress then None else Some name


/// Splits an authors text on semicolons and commas outside of angle brackets and parentheses and returns the names
/// without their email addresses and urls. Authors that have no name are left out.
let splitAuthors (text: string) =
    text
    |> withoutAddresses
    |> _.Split([| ';'; ',' |])
    |> Array.choose authorName
    |> Array.toList


/// Returns the authors of a nuspec, split on semicolons and commas, without their email addresses and urls. A nuspec
/// without an authors element has no authors. Raises a FormatException when the text is not XML.
let parseNuspecAuthors (nuspec: string) =
    try
        XDocument.Parse(nuspec).Descendants()
        |> Seq.tryFind (fun element -> element.Name.LocalName = "authors")
        |> Option.map (fun element -> splitAuthors element.Value)
        |> Option.defaultValue []
    with :? XmlException as error ->
        formatError $"a nuspec is not valid XML: %s{error.Message}"


/// Returns the author of a parsed npm package.json without the email address and the url. The author is either a string
/// such as "Name <email> (url)" or an object with a name. A manifest without a usable author has no authors.
let parseNpmAuthor manifest =
    let nameOf (text: string) = authorName text |> Option.toList

    match manifest |> tryProp "author" with
    | Some(:? JsonValue as value) -> nameOf (value.GetValue<string>())
    | Some(:? JsonObject as author) ->
        match author |> tryProp "name" with
        | Some name -> nameOf (name.GetValue<string>())
        | None -> []
    | _ -> []


/// Returns an SPDX supplier or originator for the authors of a package, or None if there are none. The value is on one
/// line. SPDX requires a Person: or Organization: prefix, and package metadata does not say which an author is, so
/// every author is written under Organization:.
let formatOriginator names =
    match names |> List.map singleLine |> List.filter (not << String.IsNullOrEmpty) with
    | [] -> None
    | names ->
        let joined = String.Join(", ", names)
        Some $"Organization: %s{joined}"


/// Sets the supplier and the originator of the NuGet and npm packages in a parsed SPDX document to the authors that the
/// lookup finds for them, and reports which packages got them and which did not. A package that has a supplier or an
/// originator already, a package without a package URL and a package of another ecosystem are left as they are.
let setOriginators authorsOf sbom =
    let isUnset name package =
        match package |> tryProp name with
        | None -> true
        | Some value -> value.GetValue<string>() = "NOASSERTION"

    let ecosystemOf package =
        package
        |> tryProp "externalRefs"
        |> Option.bind (fun refs ->
            refs.AsArray()
            |> Seq.tryPick (fun reference ->
                let locator = reference |> stringProp "referenceLocator"
                let isPurl = (reference |> stringProp "referenceType") = "purl"

                match isPurl && locator.StartsWith("pkg:", StringComparison.Ordinal) with
                | false -> None
                | true ->
                    match ecosystemOfLocator locator with
                    | Ecosystem.Other _ -> None
                    | ecosystem -> Some ecosystem
            )
        )

    let enrich package ecosystem =
        let id = PackageId.create (package |> stringProp "name") (package |> stringProp "versionInfo")
        let spdxPackage = { Ecosystem = ecosystem; Component = id }

        match authorsOf (ecosystem, id) |> formatOriginator with
        | Some value ->
            package["supplier"] <- JsonValue.Create value
            package["originator"] <- JsonValue.Create value
            Written spdxPackage
        | None -> NoAuthor spdxPackage

    let results =
        (sbom |> prop "packages").AsArray()
        |> Seq.toList
        |> List.choose (fun package ->
            ecosystemOf package
            |> Option.filter (fun _ -> isUnset "supplier" package && isUnset "originator" package)
            |> Option.map (enrich package)
        )

    {
        Enriched = results |> List.choose (function Written package -> Some package | NoAuthor _ -> None)
        Unresolved = results |> List.choose (function NoAuthor package -> Some package | Written _ -> None)
    }


/// Returns the ecosystems for which the report has packages without authors and none with authors. This is the
/// pattern of a lookup that does not work at all, for example one that looks in the wrong folder, and not of packages
/// whose metadata names no author.
let failedEcosystems report =
    let hasPackage ecosystem packages =
        packages |> List.exists (fun package -> package.Ecosystem = ecosystem)

    [ Ecosystem.Nuget; Ecosystem.Npm ]
    |> List.filter (fun ecosystem ->
        hasPackage ecosystem report.Unresolved && not (hasPackage ecosystem report.Enriched)
    )


/// Returns the authors in the nuspec of a NuGet package. NuGet stores a package in a folder named after the lowercase
/// id and version, but the nuspec in it keeps the casing of the id, so the file name is compared without regard to
/// case. A package that is in none of the folders has no authors.
let nugetAuthors folders (id: PackageId) =
    let nuspecName = $"%s{id.Name}.nuspec"

    folders
    |> List.tryPick (fun folder ->
        let versionFolder =
            Path.Combine(folder, id.Name.ToLowerInvariant(), id.Version.ToLowerInvariant())

        if Directory.Exists versionFolder then
            Directory.EnumerateFiles(versionFolder, "*.nuspec")
            |> Seq.tryFind (fun path ->
                String.Equals(Path.GetFileName path, nuspecName, StringComparison.OrdinalIgnoreCase)
            )
            |> Option.map (File.ReadAllText >> parseNuspecAuthors)
        else
            None
    )
    |> Option.defaultValue []


/// Returns the author in the package.json of an installed npm package. The package is found at the install path that
/// the lockfile gives for its name and version, under the client folder, so a package that is installed at two versions
/// gets the right one. A package that is not in the lockfile or not installed has no authors, and neither has one whose
/// installed name or version differs from the SBOM, as an alias has, so the author of another package is never used.
let npmAuthors (clientDir: string) (installPaths: Map<PackageId, string>) (id: PackageId) =
    match installPaths |> Map.tryFind id with
    | None -> []
    | Some installPath ->
        let path = Path.Combine(clientDir, installPath, "package.json")

        if File.Exists path then
            let manifest = readJson path
            let valueOf name = manifest |> tryProp name |> Option.map _.GetValue<string>()

            match valueOf "name", valueOf "version" with
            | Some name, Some version when name = id.Name && version = id.Version -> parseNpmAuthor manifest
            | _ -> []
        else
            []


/// Looks up the authors of a package. Package metadata that cannot be read is passed to warn and gives no authors, so
/// that third-party metadata cannot stop a release. An exception of another type is not caught.
let authorsOrWarn warn (lookup: PackageId -> string list) id =
    try
        lookup id
    with
    | :? FormatException
    | :? InvalidOperationException
    | :? ArgumentException
    | :? JsonException
    | :? IOException
    | :? UnauthorizedAccessException as error ->
        warn $"the authors of %s{id.Name}@%s{id.Version} cannot be read: %s{error.Message}"
        []
