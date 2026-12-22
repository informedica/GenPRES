/// The resource providers the tests of the server share.
module Informedica.GenPRES.Server.Tests.TestProviders

open System

module Resources = Informedica.GenForm.Lib.Resources
module GenFormTypes = Informedica.GenForm.Lib.Types


/// A provider that holds only the solution rules solutionRules, the predilution rules predilutions and a
/// route mapping for the route INTRAVENEUS. The rule lookup reads the additives, which answer false; every
/// other resource raises.
type SolutionRulesProvider(solutionRules: GenFormTypes.SolutionRule[], predilutions: GenFormTypes.ProductPredilution[])
    =
    interface Resources.IResourceProvider with
        member _.Get(key: Resources.ResourceKey<'T>) : 'T =
            if key.Name = Resources.Keys.isAdditive.Name then
                box (fun (_: string) -> false) :?> 'T
            elif key.Name = Resources.Keys.productPredilutions.Name then
                box predilutions :?> 'T
            else
                raise (Collections.Generic.KeyNotFoundException key.Name)

        member _.GetData() = raise (NotImplementedException())
        member _.GetUnitMappings() = raise (NotImplementedException())
        member _.GetRouteMappings() =
            [|
                {
                    GenFormTypes.Data.RouteMapping.Long = "INTRAVENEUS"
                    Short = "iv"
                }
            |]
        member _.GetValidForms() = raise (NotImplementedException())
        member _.GetFormRoutes() = [||]
        member _.GetFormularyProducts() = raise (NotImplementedException())
        member _.GetReconstitution() = raise (NotImplementedException())
        member _.GetParenteralMeds() = raise (NotImplementedException())
        member _.GetEnteralFeeding() = raise (NotImplementedException())
        member _.GetProducts() = raise (NotImplementedException())
        member _.GetDoseRules() = [||]
        member _.GetSolutionRules() = solutionRules
        member _.GetRenalRules() = [||]
        member _.GetTotals() = [||]
        member _.GetGStandProvider() = raise (NotImplementedException())
        member _.GetDepartments() = Resources.distinctNames []
        member _.GetLocations() = [||]
        member _.GetResourceInfo() = raise (NotImplementedException())


/// A provider that holds only the FormRoute rows and the Totals rows; every other resource raises, so a test
/// that passes has read no rule.
type TotalsOnly(formRoutes: GenFormTypes.FormRoute[], totalsData: GenFormTypes.Data.TotalsData[]) =
    let notRead () = raise (NotImplementedException())

    interface Resources.IResourceProvider with
        member _.Get(key: Resources.ResourceKey<'T>) : 'T = raise (Collections.Generic.KeyNotFoundException key.Name)

        member _.GetData() = notRead ()
        member _.GetUnitMappings() = notRead ()
        member _.GetRouteMappings() = [||]
        member _.GetValidForms() = notRead ()
        member _.GetFormRoutes() = formRoutes
        member _.GetFormularyProducts() = notRead ()
        member _.GetReconstitution() = notRead ()
        member _.GetParenteralMeds() = notRead ()
        member _.GetEnteralFeeding() = notRead ()
        member _.GetProducts() = notRead ()
        member _.GetDoseRules() = notRead ()
        member _.GetSolutionRules() = notRead ()
        member _.GetRenalRules() = notRead ()
        member _.GetTotals() = totalsData
        member _.GetGStandProvider() = notRead ()
        member _.GetDepartments() = notRead ()
        member _.GetLocations() = notRead ()
        member _.GetResourceInfo() = notRead ()


/// Loads every resource of the registry. Returns the errors of the first resource that fails.
let loadAllResourcesWithRegistry registry = Resources.LoadEngine registry |> Resources.loadWithEngine


/// The server environments the tests build.
module Adapters =

    open System.Security.Cryptography
    open Informedica.Utils.Lib
    open ServerApi


    /// Makes an environment over the session store with its own launch key and stub directory; demo unless
    /// GENPRES_PROD is 1. Without a store the state is kept in memory.
    let makeAppEnvOver store provider =
        let demo =
            Env.getItem "GENPRES_PROD"
            |> Option.map (fun v -> v <> "1")
            |> Option.defaultValue true

        Adapters.makeAppEnvWithSources
            // the stub EHR patients and the stub registry
            None
            None
            demo
            // no default location
            None
            store
            (LocalDate.defaultZone ())
            Session.defaultIdleLifetime
            (LaunchSeal.newKey RandomNumberGenerator.GetBytes)
            (StubDirectory.make (fun () -> DateTime.UtcNow) PublicKey.randomId)
            (StubMail.make ()).port
            provider


    /// Makes an environment without a session store.
    let makeAppEnv provider = makeAppEnvOver None provider
