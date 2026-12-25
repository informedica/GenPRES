/// The mapper of the resource files and their uploads to the contract.
module Informedica.GenPRES.Server.Tests.MappersResourceFileTests

open System
open Expecto
open Expecto.Flip
open Informedica.GenPRES.Shared.Api
open ResourceUpload
open ServerApi


/// Converts a time in UTC to the time in the Netherlands.
let localTime utc =
    let zone = LocalDate.zoneOf "Europe/Amsterdam" |> Result.defaultWith failtest
    utc |> LocalDate.localTime zone


[<Tests>]
let tests =
    testList
        "ResourceFileMapper"
        [
            test "every kind maps to the contract and back, with the same key" {
                let shared = FileKind.all |> List.map ResourceFileMapper.toSharedKind

                shared
                |> List.map ResourceFileMapper.fromSharedKind
                |> Expect.equal "round trip" FileKind.all

                shared
                |> List.map ResourceFileKind.key
                |> Expect.equal "the client uploads to the key the server reads" (FileKind.all |> List.map FileKind.key)
            }

            test "every stored file name starts with the contract key of its kind" {
                for isDemo in [ true; false ] do
                    for kind in FileKind.all do
                        kind
                        |> FileKind.fileName isDemo
                        |> Expect.stringStarts
                            "the start of the name"
                            (kind |> ResourceFileMapper.toSharedKind |> ResourceFileKind.key)
            }

            for utc, expected in
                [
                    DateTime(2026, 12, 24, 23, 30, 59), "2026-12-25 00:30"
                    DateTime(2026, 7, 1, 12, 5, 0), "2026-07-01 14:05"
                ] do
                test $"an upload shows the local time %s{expected}" {
                    {
                        SizeBytes = 5L
                        StoredAt = utc
                    }
                    |> ResourceFileMapper.toSharedUpload localTime
                    |> Expect.equal
                        "the upload"
                        {
                            SizeBytes = 5L
                            UploadedAt = expected
                        }
                }

            test "a file with its uploads maps to the contract" {
                let stored size =
                    {
                        SizeBytes = size
                        StoredAt = DateTime(2026, 12, 24, 13, 5, 0)
                    }

                let uploaded size =
                    {
                        SizeBytes = size
                        UploadedAt = "2026-12-24 14:05"
                    }

                let file: FileStatus =
                    {
                        Kind = FileKind.Products
                        FileName = "product.demo"
                        Uploaded = Some(stored 5L)
                        Use = FileUse.InUse
                        Pending = Some(PendingChange.Replace(stored 6L))
                        Original = OriginalFile.Missing
                    }

                let expected: ResourceFile =
                    {
                        Kind = ResourceFileKind.Products
                        FileName = "product.demo"
                        Uploaded = Some(uploaded 5L)
                        Use = ResourceFileUse.InUse
                        Pending = Some(PendingFile.Replace(uploaded 6L))
                        Original = ResourceFileOriginal.Missing
                    }

                file
                |> ResourceFileMapper.toShared localTime
                |> Expect.equal "a file that waits" expected

                { file with
                    Use = FileUse.AfterRestart
                    Pending = Some PendingChange.Restore
                    Original = OriginalFile.Available
                }
                |> ResourceFileMapper.toShared localTime
                |> Expect.equal
                    "a restore that waits"
                    { expected with
                        Use = ResourceFileUse.AfterRestart
                        Pending = Some PendingFile.Restore
                        Original = ResourceFileOriginal.Available
                    }
            }
        ]
