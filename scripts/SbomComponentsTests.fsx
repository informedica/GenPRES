// Tests for the parsing and the comparison in scripts/SbomScope.fsx.
//
// Run with: dotnet fsi scripts/SbomComponentsTests.fsx

#r "nuget: Expecto"

#load "SbomScope.fsx"

open System
open System.IO
open System.Text.Json.Nodes
open Expecto
open Expecto.Flip
open SbomScope


let parse (json: string) = JsonNode.Parse json


let depsJson =
    """
{
  "libraries": {
    "Informedica.GenPRES.Server/1.0.0": { "type": "project" },
    "Newtonsoft.Json/13.0.3": { "type": "package" },
    "Microsoft.NETCore.App.Ref/10.0.0": { "type": "referencepack" }
  }
}"""

let lockJson =
    """
{
  "packages": {
    "": { "devDependencies": { "vite": "^5.0.0" } },
    "node_modules/react": { "version": "18.3.1" },
    "node_modules/vite": { "version": "5.4.0", "dev": true },
    "node_modules/vite/node_modules/esbuild": { "version": "0.21.5", "dev": true },
    "node_modules/@mui/material": { "version": "6.0.0" }
  }
}"""

let spdxJson =
    """
{
  "packages": [
    { "name": "Newtonsoft.Json", "versionInfo": "13.0.3",
      "externalRefs": [ { "referenceType": "purl", "referenceLocator": "pkg:nuget/Newtonsoft.Json@13.0.3" } ] },
    { "name": "@mui/material", "versionInfo": "6.0.0",
      "externalRefs": [ { "referenceType": "purl", "referenceLocator": "pkg:npm/%40mui/material@6.0.0" } ] },
    { "name": "Root", "versionInfo": "1.0.0" }
  ]
}"""

let paketLines =
    [
        "STORAGE: NONE"
        "NUGET"
        "  remote: https://api.nuget.org/v3/index.json"
        "    Newtonsoft.Json (13.0.3)"
        "      FSharp.Core (>= 4.3.4)"
        "GROUP Client"
        "NUGET"
        "    Fable.Core (4.0.0)"
        "GROUP Test"
        "NUGET"
        "    Expecto (10.2.0)"
        "    Newtonsoft.Json (13.0.3)"
    ]

let pkg name version = PackageId.create name version


let parseDepsTests =
    testList
        "parseDeps"
        [
            test "reads the kind and the identity of an entry" {
                parse depsJson
                |> parseDeps
                |> Expect.equal
                    "libraries"
                    [
                        { Id = pkg "Informedica.GenPRES.Server" "1.0.0"
                          Kind = LibraryKind.Project }
                        { Id = pkg "Newtonsoft.Json" "13.0.3"
                          Kind = LibraryKind.Package }
                        { Id = pkg "Microsoft.NETCore.App.Ref" "10.0.0"
                          Kind = LibraryKind.Other "referencepack" }
                    ]
            }

            test "a key without a version raises a FormatException" {
                (fun () -> parse """{ "libraries": { "NoVersion": { "type": "package" } } }""" |> parseDeps |> ignore)
                |> Expect.throwsT<System.FormatException> "key"
            }

            test "a missing libraries property raises a FormatException" {
                (fun () -> parse "{}" |> parseDeps |> ignore)
                |> Expect.throwsT<System.FormatException> "property"
            }
        ]


let parsePaketLockTests =
    testList
        "parsePaketLock"
        [
            test "puts the lines before the first group header in Main and skips dependency lines" {
                paketLines
                |> parsePaketLock
                |> List.map (fun entry -> entry.Group, entry.PackageName)
                |> Expect.equal
                    "entries"
                    [
                        "Main", "Newtonsoft.Json"
                        "Client", "Fable.Core"
                        "Test", "Expecto"
                        "Test", "Newtonsoft.Json"
                    ]
            }
        ]


let parseLockfileTests =
    testList
        "parseLockfile"
        [
            test "reads the name after the last node_modules segment and the dev mark" {
                parse lockJson
                |> parseLockfile
                |> List.map (fun entry -> entry.Package.Name, entry.IsDev)
                |> Expect.equal
                    "entries"
                    [ "react", false; "vite", true; "esbuild", true; "@mui/material", false ]
            }

            test "a key without a node_modules segment raises a FormatException" {
                let lockfile = parse """{ "packages": { "../shared": { "version": "1.0.0" } } }"""

                (fun () -> lockfile |> parseLockfile |> ignore)
                |> Expect.throwsT<System.FormatException> "segment"
            }
        ]


let removeDevEntriesTests =
    testList
        "removeDevEntries"
        [
            test "removes the dev entries and the devDependencies of the root" {
                let lockfile = parse lockJson
                let removed = removeDevEntries lockfile

                removed |> Expect.equal "removed" 2

                lockfile
                |> parseLockfile
                |> List.map (fun entry -> entry.Package.Name)
                |> Expect.equal "kept" [ "react"; "@mui/material" ]

                lockfile
                |> prop "packages"
                |> prop ""
                |> tryProp "devDependencies"
                |> Expect.isNone "devDependencies"
            }

            test "removeDevDependencies removes the devDependencies of a manifest" {
                let manifest =
                    parse """{ "name": "x", "devDependencies": { "vite": "5" }, "dependencies": { "react": "18" } }"""

                removeDevDependencies manifest

                manifest |> tryProp "devDependencies" |> Expect.isNone "devDependencies"
                manifest |> tryProp "dependencies" |> Expect.isSome "dependencies"
            }
        ]


let parseSpdxTests =
    testList
        "parseSpdx"
        [
            test "reads the ecosystem from the package URL and skips a package without one" {
                parse spdxJson
                |> parseSpdx
                |> Expect.equal
                    "packages"
                    [
                        { Ecosystem = Ecosystem.Nuget
                          Component = pkg "Newtonsoft.Json" "13.0.3" }
                        { Ecosystem = Ecosystem.Npm
                          Component = pkg "@mui/material" "6.0.0" }
                    ]
            }
        ]


let checkScopeTests =
    let shipping = set [ "Main"; "Client" ]
    let libraries = parse depsJson |> parseDeps
    let paket = parsePaketLock paketLines
    let npm = parse lockJson |> parseLockfile
    let spdx = parse spdxJson |> parseSpdx

    let nuget name version =
        { Ecosystem = Ecosystem.Nuget
          Component = pkg name version }

    let npmPackage name version =
        { Ecosystem = Ecosystem.Npm
          Component = pkg name version }

    testList
        "checkScope"
        [
            test "an SBOM of the shipped packages is clean" {
                checkScope shipping libraries paket npm spdx
                |> ScopeReport.isClean
                |> Expect.isTrue "clean"
            }

            test "a shipped package that the SBOM lacks is missing, whatever the case of its name" {
                let report = checkScope shipping libraries paket npm [ nuget "newtonsoft.JSON" "13.0.4" ]

                report.Missing |> Expect.equal "missing" (set [ pkg "newtonsoft.json" "13.0.3" ])
            }

            test "a package only in a non-shipping group is leaked, one also in a shipping group is not" {
                let report = checkScope shipping libraries paket npm (spdx @ [ nuget "Expecto" "10.2.0" ])

                report.LeakedNuget |> Expect.equal "leaked" (set [ pkg "expecto" "10.2.0" ])
            }

            test "an npm package that the lockfile marks dev only is leaked" {
                let report = checkScope shipping libraries paket npm (spdx @ [ npmPackage "vite" "5.4.0" ])

                report.LeakedNpm |> Expect.equal "leaked" (set [ pkg "vite" "5.4.0" ])
            }

            test "an npm package that is dev in one place and not dev in another is not leaked" {
                let npm = npm @ [ { Package = pkg "vite" "5.4.0"; IsDev = false } ]
                let report = checkScope shipping libraries paket npm (spdx @ [ npmPackage "vite" "5.4.0" ])

                report.LeakedNpm |> Expect.isEmpty "leaked"
            }
        ]


let nuspec (authors: string) =
    $"""<?xml version="1.0" encoding="utf-8"?>
<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
  <metadata>
    <id>Some.Package</id>
    <authors>%s{authors}</authors>
  </metadata>
</package>"""


let parseNuspecAuthorsTests =
    testList
        "parseNuspecAuthors"
        [
            test "returns the authors element of a nuspec with a namespace" {
                nuspec "James Newton-King"
                |> parseNuspecAuthors
                |> Expect.equal "authors" [ "James Newton-King" ]
            }

            test "splits authors on semicolons and commas and trims them" {
                nuspec "Tomas Petricek;Gustavo Guerra , Colin Bull"
                |> parseNuspecAuthors
                |> Expect.equal "authors" [ "Tomas Petricek"; "Gustavo Guerra"; "Colin Bull" ]
            }

            test "returns no authors when the element is missing" {
                "<package><metadata><id>X</id></metadata></package>"
                |> parseNuspecAuthors
                |> Expect.isEmpty "authors"
            }

            test "drops an email and a url that follow a name" {
                nuspec "John Smith &lt;john@x.com&gt; (http://x), Jane Doe (JD)"
                |> parseNuspecAuthors
                |> Expect.equal "authors" [ "John Smith"; "Jane Doe" ]
            }

            test "puts a name on one line and drops an author that is only an email or a url" {
                nuspec "A\n   B;jane@x.com;https://x.com/jane"
                |> parseNuspecAuthors
                |> Expect.equal "authors" [ "A B" ]
            }

            test "raises a FormatException for text that is not XML" {
                Expect.throwsT<System.FormatException> "not xml" (fun () -> parseNuspecAuthors "not xml" |> ignore)
            }
        ]


let parseNpmAuthorTests =
    testList
        "parseNpmAuthor"
        [
            test "returns the name of an author string and drops the email and the url" {
                parse """{ "author": "Jane Doe <jane@example.com> (https://example.com)" }"""
                |> parseNpmAuthor
                |> Expect.equal "authors" [ "Jane Doe" ]
            }

            test "drops every email, url and nickname and keeps one space between the words" {
                parse """{ "author": "Jane (JD) Doe <j@x.com> (https://x.com)" }"""
                |> parseNpmAuthor
                |> Expect.equal "authors" [ "Jane Doe" ]
            }

            test "returns no authors for an author that is only an email or a url" {
                parse """{ "author": "jane@x.com" }""" |> parseNpmAuthor |> Expect.isEmpty "email"
                parse """{ "author": "https://x.com/jane" }""" |> parseNpmAuthor |> Expect.isEmpty "url"
            }

            test "puts an author on one line" {
                parse """{ "author": "Jane\n\t Doe" }"""
                |> parseNpmAuthor
                |> Expect.equal "authors" [ "Jane Doe" ]
            }

            test "returns the name of an author object" {
                parse """{ "author": { "name": "Jane Doe", "email": "jane@example.com" } }"""
                |> parseNpmAuthor
                |> Expect.equal "authors" [ "Jane Doe" ]
            }

            test "returns no authors when the manifest has none" {
                parse """{ "name": "x" }""" |> parseNpmAuthor |> Expect.isEmpty "authors"
            }

            test "returns no authors for an empty author string or an author object without a name" {
                parse """{ "author": "" }""" |> parseNpmAuthor |> Expect.isEmpty "empty string"
                parse """{ "author": { "email": "a@b.c" } }""" |> parseNpmAuthor |> Expect.isEmpty "no name"
            }
        ]


let formatOriginatorTests =
    testList
        "formatOriginator"
        [
            test "returns None without names" {
                formatOriginator [] |> Expect.isNone "none"
                formatOriginator [ " "; "" ] |> Expect.isNone "blank"
            }

            test "puts the value on one line" {
                formatOriginator [ "Foo\n  Bar\tBaz" ]
                |> Expect.equal "value" (Some "Organization: Foo Bar Baz")
            }

            test "joins the names behind the Organization prefix" {
                formatOriginator [ "Tomas Petricek"; " Colin Bull " ]
                |> Expect.equal "value" (Some "Organization: Tomas Petricek, Colin Bull")
            }
        ]


let setOriginatorsTests =
    let sbom () =
        parse
            """
{
  "packages": [
    { "name": "Newtonsoft.Json", "versionInfo": "13.0.3", "supplier": "NOASSERTION",
      "externalRefs": [ { "referenceType": "purl", "referenceLocator": "pkg:nuget/Newtonsoft.Json@13.0.3" } ] },
    { "name": "@mui/material", "versionInfo": "6.0.0", "supplier": "NOASSERTION",
      "externalRefs": [ { "referenceType": "purl", "referenceLocator": "pkg:npm/%40mui/material@6.0.0" } ] },
    { "name": "left-pad", "versionInfo": "1.3.0", "supplier": "NOASSERTION",
      "externalRefs": [ { "referenceType": "purl", "referenceLocator": "pkg:npm/left-pad@1.3.0" } ] },
    { "name": "Root", "versionInfo": "1.0.0", "supplier": "Organization: Informedica" },
    { "name": "NoPurl", "versionInfo": "1.0.0", "supplier": "NOASSERTION" },
    { "name": "Maven", "versionInfo": "1.0.0", "supplier": "NOASSERTION",
      "externalRefs": [ { "referenceType": "purl", "referenceLocator": "pkg:maven/org.x/Maven@1.0.0" } ] },
    { "name": "Original", "versionInfo": "1.0.0", "supplier": "NOASSERTION", "originator": "Organization: Keep",
      "externalRefs": [ { "referenceType": "purl", "referenceLocator": "pkg:nuget/Original@1.0.0" } ] }
  ]
}"""

    let lookup (ecosystem, id: PackageId) =
        match ecosystem, id.Name with
        | Ecosystem.Nuget, "Newtonsoft.Json" -> [ "James Newton-King" ]
        | Ecosystem.Npm, "@mui/material" -> [ "MUI Team" ]
        | _, "NoPurl"
        | _, "Maven"
        | _, "Original" -> [ "Someone" ]
        | _ -> []

    let packageAt (index: int) node = (node |> prop "packages").AsArray()[index]

    let field name node index =
        node |> packageAt index |> tryProp name |> Option.map _.GetValue<string>()

    testList
        "setOriginators"
        [
            test "sets the supplier and the originator of a package that has authors" {
                let node = sbom ()
                setOriginators lookup node |> ignore

                field "supplier" node 0 |> Expect.equal "supplier" (Some "Organization: James Newton-King")
                field "originator" node 0 |> Expect.equal "originator" (Some "Organization: James Newton-King")
                field "supplier" node 1 |> Expect.equal "scoped npm" (Some "Organization: MUI Team")
            }

            test "leaves a package without authors as it is and reports it" {
                let node = sbom ()
                let report = setOriginators lookup node

                field "supplier" node 2 |> Expect.equal "supplier" (Some "NOASSERTION")
                field "originator" node 2 |> Expect.isNone "originator"

                report.Unresolved
                |> Expect.equal "unresolved" [ { Ecosystem = Ecosystem.Npm; Component = pkg "left-pad" "1.3.0" } ]

                report.Enriched |> List.length |> Expect.equal "enriched" 2
            }

            test "leaves a package without a package URL alone" {
                let node = sbom ()
                setOriginators lookup node |> ignore

                field "supplier" node 3 |> Expect.equal "supplier" (Some "Organization: Informedica")
                field "originator" node 3 |> Expect.isNone "originator"
            }

            test "leaves a package without a package URL that has no supplier alone" {
                let node = sbom ()
                let report = setOriginators lookup node

                field "supplier" node 4 |> Expect.equal "supplier" (Some "NOASSERTION")
                field "originator" node 4 |> Expect.isNone "originator"
                report.Unresolved |> List.map _.Component.Name |> List.contains "NoPurl" |> Expect.isFalse "unresolved"
            }

            test "leaves a package of another ecosystem alone and does not report it" {
                let node = sbom ()
                let report = setOriginators lookup node

                field "supplier" node 5 |> Expect.equal "supplier" (Some "NOASSERTION")
                field "originator" node 5 |> Expect.isNone "originator"
                report.Unresolved |> List.map _.Component.Name |> List.contains "Maven" |> Expect.isFalse "unresolved"
            }

            test "does not replace an originator that is already set" {
                let node = sbom ()
                setOriginators lookup node |> ignore

                field "originator" node 6 |> Expect.equal "originator" (Some "Organization: Keep")
                field "supplier" node 6 |> Expect.equal "supplier" (Some "NOASSERTION")
            }

            test "does not replace a supplier that is already set" {
                let node = sbom ()
                (node |> packageAt 0)["supplier"] <- JsonValue.Create "Organization: Someone"
                setOriginators lookup node |> ignore

                field "supplier" node 0 |> Expect.equal "supplier" (Some "Organization: Someone")
            }
        ]


let npmInstallPathsTests =
    testList
        "npmInstallPaths"
        [
            test "maps a package to its install path, also when it is nested" {
                let lockfile =
                    parse
                        """
{
  "packages": {
    "": {},
    "node_modules/react-is": { "version": "19.2.5" },
    "node_modules/prop-types/node_modules/react-is": { "version": "16.13.1" },
    "node_modules/@mui/material": { "version": "6.0.0" }
  }
}"""

                npmInstallPaths lockfile
                |> Expect.equal
                    "paths"
                    (Map.ofList
                        [
                            pkg "react-is" "19.2.5", "node_modules/react-is"
                            pkg "react-is" "16.13.1", "node_modules/prop-types/node_modules/react-is"
                            pkg "@mui/material" "6.0.0", "node_modules/@mui/material"
                        ])
            }

            test "keeps the first path of a package that is installed twice" {
                let lockfile =
                    parse
                        """
{
  "packages": {
    "node_modules/ms": { "version": "2.1.3" },
    "node_modules/debug/node_modules/ms": { "version": "2.1.3" }
  }
}"""

                npmInstallPaths lockfile
                |> Expect.equal "paths" (Map.ofList [ pkg "ms" "2.1.3", "node_modules/ms" ])
            }
        ]


let failedEcosystemsTests =
    let package ecosystem = { Ecosystem = ecosystem; Component = pkg "x" "1.0.0" }

    testList
        "failedEcosystems"
        [
            test "an ecosystem with packages and none enriched has failed" {
                { Enriched = []
                  Unresolved = [ package Ecosystem.Npm; package Ecosystem.Nuget ] }
                |> failedEcosystems
                |> Expect.equal "failed" [ Ecosystem.Nuget; Ecosystem.Npm ]
            }

            test "an ecosystem with at least one package enriched has not failed" {
                { Enriched = [ package Ecosystem.Nuget ]
                  Unresolved = [ package Ecosystem.Nuget; package Ecosystem.Npm ] }
                |> failedEcosystems
                |> Expect.equal "failed" [ Ecosystem.Npm ]
            }

            test "an ecosystem without packages has not failed" {
                { Enriched = []; Unresolved = [] } |> failedEcosystems |> Expect.isEmpty "failed"
            }
        ]


let authorsOrWarnTests =
    let lookupRaising (error: exn) (_: PackageId) : string list = raise error

    testList
        "authorsOrWarn"
        [
            for name, error in
                [
                    "FormatException", FormatException "bad" :> exn
                    "InvalidOperationException", InvalidOperationException "bad"
                    "ArgumentException", ArgumentException "duplicate key"
                    "IOException", IOException "bad"
                    "FileNotFoundException", FileNotFoundException "bad"
                    "UnauthorizedAccessException", UnauthorizedAccessException "bad"
                ] do
                test $"a lookup that raises %s{name} gives no authors and one warning" {
                    let warnings = ResizeArray<string>()

                    authorsOrWarn warnings.Add (lookupRaising error) (pkg "x" "1.0.0")
                    |> Expect.isEmpty "authors"

                    warnings.Count |> Expect.equal "warnings" 1
                    warnings[0] |> Expect.stringContains "names the package" "x@1.0.0"
                }

            test "a lookup that finds authors returns them without a warning" {
                let warnings = ResizeArray<string>()

                authorsOrWarn warnings.Add (fun _ -> [ "A" ]) (pkg "x" "1.0.0")
                |> Expect.equal "authors" [ "A" ]

                warnings.Count |> Expect.equal "warnings" 0
            }

            test "an exception of another type is not caught" {
                let lookup = lookupRaising (InvalidCastException "bad")

                Expect.throwsT<InvalidCastException>
                    "propagates"
                    (fun () -> authorsOrWarn ignore lookup (pkg "x" "1.0.0") |> ignore)
            }
        ]


/// Runs a test with an empty folder that is deleted afterwards.
let withTempDir (f: string -> unit) =
    let dir = Path.Combine(Path.GetTempPath(), $"sbom-tests-%s{Guid.NewGuid().ToString()}")
    Directory.CreateDirectory dir |> ignore

    try
        f dir
    finally
        Directory.Delete(dir, true)


let writeFile (path: string) (text: string) =
    Directory.CreateDirectory(Path.GetDirectoryName path) |> ignore
    File.WriteAllText(path, text)


let nugetAuthorsTests =
    testList
        "nugetAuthors"
        [
            test "finds the nuspec in the lowercase folder of the id and version, whatever the case of its name" {
                withTempDir (fun dir ->
                    writeFile (Path.Combine(dir, "fparsec", "1.1.1", "FParsec.nuspec")) (nuspec "Stephan Tolksdorf")

                    nugetAuthors [ dir ] (pkg "FParsec" "1.1.1")
                    |> Expect.equal "authors" [ "Stephan Tolksdorf" ]
                )
            }

            test "looks in every folder" {
                withTempDir (fun dir ->
                    let first = Path.Combine(dir, "first")
                    let second = Path.Combine(dir, "second")
                    Directory.CreateDirectory first |> ignore
                    let file = Path.Combine(second, "serilog", "4.0.0", "serilog.nuspec")
                    writeFile file (nuspec "Serilog Contributors")

                    nugetAuthors [ first; second ] (pkg "Serilog" "4.0.0")
                    |> Expect.equal "authors" [ "Serilog Contributors" ]
                )
            }

            test "returns no authors for another version or a package that is not there" {
                withTempDir (fun dir ->
                    writeFile (Path.Combine(dir, "serilog", "4.0.0", "serilog.nuspec")) (nuspec "Serilog Contributors")

                    nugetAuthors [ dir ] (pkg "Serilog" "4.0.1") |> Expect.isEmpty "version"
                    nugetAuthors [ dir ] (pkg "Other" "4.0.0") |> Expect.isEmpty "package"
                    nugetAuthors [] (pkg "Serilog" "4.0.0") |> Expect.isEmpty "no folders"
                )
            }

            test "does not take the nuspec of another package in the same version folder" {
                withTempDir (fun dir ->
                    writeFile (Path.Combine(dir, "serilog", "4.0.0", "other.nuspec")) (nuspec "Someone Else")

                    nugetAuthors [ dir ] (pkg "Serilog" "4.0.0") |> Expect.isEmpty "authors"
                )
            }
        ]


let npmAuthorsTests =
    let manifest name version author =
        $"""{{ "name": "%s{name}", "version": "%s{version}", "author": "%s{author}" }}"""

    testList
        "npmAuthors"
        [
            test "reads the package.json at the install path, also of a nested package" {
                withTempDir (fun dir ->
                    let top = Path.Combine(dir, "node_modules", "react-is", "package.json")
                    writeFile top (manifest "react-is" "19.2.5" "Meta")

                    writeFile
                        (Path.Combine(dir, "node_modules", "prop-types", "node_modules", "react-is", "package.json"))
                        (manifest "react-is" "16.13.1" "Facebook")

                    let paths =
                        Map.ofList
                            [
                                pkg "react-is" "19.2.5", "node_modules/react-is"
                                pkg "react-is" "16.13.1", "node_modules/prop-types/node_modules/react-is"
                            ]

                    npmAuthors dir paths (pkg "react-is" "19.2.5") |> Expect.equal "top level" [ "Meta" ]
                    npmAuthors dir paths (pkg "react-is" "16.13.1") |> Expect.equal "nested" [ "Facebook" ]
                )
            }

            test "returns no authors when the installed version differs from the SBOM" {
                withTempDir (fun dir ->
                    writeFile (Path.Combine(dir, "node_modules", "ms", "package.json")) (manifest "ms" "2.1.2" "Vercel")

                    npmAuthors dir (Map.ofList [ pkg "ms" "2.1.3", "node_modules/ms" ]) (pkg "ms" "2.1.3")
                    |> Expect.isEmpty "authors"
                )
            }

            test "returns no authors when the installed package has another name, as an alias has" {
                withTempDir (fun dir ->
                    let file = Path.Combine(dir, "node_modules", "foo", "package.json")
                    writeFile file (manifest "bar" "1.0.0" "Bar Author")

                    npmAuthors dir (Map.ofList [ pkg "foo" "1.0.0", "node_modules/foo" ]) (pkg "foo" "1.0.0")
                    |> Expect.isEmpty "authors"
                )
            }

            test "returns no authors for a package that is not in the lockfile or not installed" {
                withTempDir (fun dir ->
                    npmAuthors dir Map.empty (pkg "ms" "2.1.3") |> Expect.isEmpty "not in lockfile"

                    npmAuthors dir (Map.ofList [ pkg "ms" "2.1.3", "node_modules/ms" ]) (pkg "ms" "2.1.3")
                    |> Expect.isEmpty "not installed"
                )
            }

            test "a package.json with a duplicate key raises an ArgumentException that authorsOrWarn handles" {
                withTempDir (fun dir ->
                    writeFile
                        (Path.Combine(dir, "node_modules", "x", "package.json"))
                        """{ "name": "x", "version": "1.0.0", "author": "A", "author": "B" }"""

                    let lookup = npmAuthors dir (Map.ofList [ pkg "x" "1.0.0", "node_modules/x" ])
                    let warnings = ResizeArray<string>()

                    authorsOrWarn warnings.Add lookup (pkg "x" "1.0.0") |> Expect.isEmpty "authors"
                    warnings.Count |> Expect.equal "warnings" 1
                )
            }
        ]


let authorNameTests =
    testList
        "authorName"
        [
            test "returns the name without its email address, url and nickname" {
                authorName "Jane (JD) Doe <j@x.com> (https://x.com)" |> Expect.equal "name" (Some "Jane Doe")
            }

            test "returns None for an empty text and for a text that is only an email address or a url" {
                authorName "" |> Expect.isNone "empty"
                authorName "  " |> Expect.isNone "blank"
                authorName "jane@x.com" |> Expect.isNone "email"
                authorName "https://x.com/jane" |> Expect.isNone "url"
                authorName "www.x.com" |> Expect.isNone "www"
                authorName "<jane@x.com>" |> Expect.isNone "only an address in brackets"
            }

            test "keeps a name that contains an at sign next to other words" {
                authorName "Jane @ Acme" |> Expect.equal "name" (Some "Jane @ Acme")
            }
        ]


runTestsWithCLIArgs
    []
    [| "--summary" |]
    (testList
        "sbom scope"
        [
            parseDepsTests
            parsePaketLockTests
            parseLockfileTests
            removeDevEntriesTests
            parseSpdxTests
            checkScopeTests
            authorNameTests
            parseNuspecAuthorsTests
            parseNpmAuthorTests
            formatOriginatorTests
            setOriginatorsTests
            npmInstallPathsTests
            failedEcosystemsTests
            authorsOrWarnTests
            nugetAuthorsTests
            npmAuthorsTests
        ])
|> exit
