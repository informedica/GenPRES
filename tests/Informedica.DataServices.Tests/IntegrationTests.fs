module IntegrationTests

// Runs against the acceptance environment of the hospital patient data provider when these are set, and is skipped
// otherwise:
//   GENPRES_PATIENT_DATA_IT                     mv6 or dataplatform
//   GENPRES_PATIENT_DATA_IT_CONNECTION          the connection string (the production database for mv6)
//   GENPRES_PATIENT_DATA_IT_ARCHIVE_CONNECTION  the mv6 archive database
//   GENPRES_PATIENT_DATA_IT_MAPPING             the mapping file of the hospital, with its queries file beside it
//   GENPRES_PATIENT_DATA_IT_PATIENT             a hospital number of a test patient that is admitted
//   GENPRES_PATIENT_DATA_IT_LOGIN               a login of a user in the source

open System
open System.IO
open Expecto
open Expecto.Flip
open Informedica.DataServices.Lib


let env name =
    Environment.GetEnvironmentVariable name
    |> Option.ofObj
    |> Option.filter (String.IsNullOrWhiteSpace >> not)


/// The mapping file of GENPRES_PATIENT_DATA_IT_MAPPING. The demo file in the repository has no real queries.
let mapping () =
    env "GENPRES_PATIENT_DATA_IT_MAPPING"
    |> Option.defaultWith (fun () -> failtest "GENPRES_PATIENT_DATA_IT_MAPPING is not set")
    |> fun path -> File.ReadAllText path, File.ReadAllText(Path.ChangeExtension(path, ".sql"))
    ||> Mapping.parseSettings
    |> Result.defaultWith (fun e -> failtest $"%A{e}")


let source () =
    match env "GENPRES_PATIENT_DATA_IT", env "GENPRES_PATIENT_DATA_IT_CONNECTION" with
    | Some "mv6", Some prod ->
        env "GENPRES_PATIENT_DATA_IT_ARCHIVE_CONNECTION"
        |> Option.map (fun arch -> PatientDataSource.Mv6(prod, arch))
    | Some "dataplatform", Some conn -> Some(PatientDataSource.DataPlatform conn)
    | _ -> None


[<Tests>]
let tests =
    testList
        "Integration with the hospital patient data provider"
        [
            test "reads the test patient" {
                match source (), env "GENPRES_PATIENT_DATA_IT_PATIENT" with
                | Some src, Some hn ->
                    match
                        PatientDataProvider.read (mapping ()) (TimeSpan.FromSeconds 30.) src DateTime.Now hn
                        |> Async.RunSynchronously
                    with
                    | Ok(Some pat) -> pat.Identity |> Expect.isSome "identified"
                    | other -> failtest $"%A{other}"
                | _ -> skiptest "GENPRES_PATIENT_DATA_IT* not set"
            }

            test "an unknown hospital number gives no patient" {
                match source () with
                | Some src ->
                    PatientDataProvider.read (mapping ()) (TimeSpan.FromSeconds 30.) src DateTime.Now "0000000"
                    |> Async.RunSynchronously
                    |> Expect.equal "none" (Ok None)
                | None -> skiptest "GENPRES_PATIENT_DATA_IT* not set"
            }

            test "looks up the test login and its active patient" {
                match source (), env "GENPRES_PATIENT_DATA_IT_LOGIN" with
                | Some src, Some login ->
                    match
                        UserRegistry.read (mapping ()) (TimeSpan.FromSeconds 30.) src login
                        |> Async.RunSynchronously
                    with
                    | Ok(Some _) -> ()
                    | other -> failtest $"%A{other}"

                    match
                        UserRegistry.activePatient (mapping ()) (TimeSpan.FromSeconds 30.) src DateTime.Now login
                        |> Async.RunSynchronously
                    with
                    | Ok _ -> ()
                    | Error e -> failtest e
                | _ -> skiptest "GENPRES_PATIENT_DATA_IT* not set"
            }
        ]
