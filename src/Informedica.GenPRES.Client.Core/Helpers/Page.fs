namespace Informedica.GenPRES.Client.Core.Helpers

/// Holds the Page type, with one case for each page of the side menu.
module Page =


    /// A page of the application, one entry of the side menu.
    [<RequireQualifiedAccess>]
    type Page =
        | LifeSupport
        | ContinuousMeds
        | Prescribe
        | Nutrition
        | OrderPlan
        | Formulary
        | Parenteralia
        | Interactions
        | Settings
        | Help


    /// Every page, in the order of the side menu.
    let all =
        [
            Page.LifeSupport
            Page.ContinuousMeds
            Page.Prescribe
            Page.Nutrition
            Page.OrderPlan
            Page.Interactions
            Page.Formulary
            Page.Parenteralia
            Page.Settings
            Page.Help
        ]
