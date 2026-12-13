namespace Informedica.GenForm.Lib


/// The dose rule selection of a kind: the rows of the "RuleSets" sheet of one category.
type RuleSet =
    {
        /// What the rule set selects the dose rules for
        Kind: RuleSetKind
        /// The label of the rule set
        Label: string
        /// The rows of the rule set
        Rows: RuleSetData[]
    }


/// Checks the rows of the RuleSets sheet against the dose rules, expands the rows without a generic, builds a rule set
/// per kind and selects the rows of a rule set for a patient.
module RuleSet =

    open Informedica.Utils.Lib.BCL


    /// The names of a dose rule that the checks and the expansion of the rule set rows match on.
    type DoseRuleNames =
        {
            /// The indication of the dose rule
            Indication: string
            /// The name of the generic as in the Formulary sheet
            Generic: string
            /// The generic name, followed in brackets by the brand or the form when the dose rule is
            /// restricted to one
            Label: string
            /// The component of the dose rule, used to look up the products
            Component: string
            /// The route of the dose rule
            Route: string
            /// The pharmaceutical form of the dose rule; empty when the dose rule names no form
            Form: string
            /// The brand of the trade products of the dose rule; empty when the dose rule names no brand
            Brand: string
            /// The GPKs of the products of the dose rule; empty when the dose rule names no GPKs
            GPKs: string[]
            /// The HPKs of the trade products of the dose rule; empty when the dose rule names no HPKs
            HPKs: string[]
            /// The dose type of the dose rule with its text
            DoseType: DoseType
        }


    /// Reads the names of each dose rule row: indication, generic, label, component, route, form, brand, GPKs, HPKs
    /// and dose type.
    module DoseRuleNames =

        /// Returns the names of every dose rule row.
        let ofData (doseRules: DoseRuleData[]) =
            doseRules
            |> Array.map (fun d ->
                {
                    Indication = d.Indication
                    Generic = d.Generic.Name
                    Label = d.Generic |> GenericLabel.ofGenericData |> GenericLabel.toString
                    Component = d.ScheduleData.DoseLimitData.Component
                    Route = d.Route
                    Form = d.Generic.Form
                    Brand = d.Generic.Brand
                    GPKs = d.Generic.GPKs
                    HPKs = d.Generic.HPKs
                    DoseType = DoseType.fromString d.ScheduleData.DoseType d.ScheduleData.DoseText
                }
            )


    /// Checks the rows against the dose rules, and returns a warning for: a category with more than one label; an
    /// indication that no dose rule has; a generic that no dose rule under the indication has as a label, with the
    /// labels to use when dose rules have it as a generic name; and a component of a dose rule under the indication of
    /// a row for which hasProduct finds no product on the route of the dose rule, with the form, brand, GPKs and HPKs
    /// the dose rule names.
    let check hasProduct (doseRules: DoseRuleNames[]) (rows: RuleSetData[]) =
        let pairs = doseRules |> Array.map (fun d -> d.Indication, d.Label) |> Set.ofArray
        let indications = pairs |> Set.map fst

        // The labels of the dose rules under the indication whose generic name is the generic.
        let labelsOf indication generic =
            doseRules
            |> Array.filter (fun d -> d.Indication = indication && d.Generic = generic)
            |> Array.map _.Label
            |> Array.distinct

        // The text of the warning for a component without a product on the route of its dose rule.
        let noProduct (d: DoseRuleNames) =
            let codes = String.concat ", "

            [
                $"no product for the route %s{d.Route}"
                if d.Form |> String.notEmpty then
                    $"in the form %s{d.Form}"
                if d.Brand |> String.notEmpty then
                    $"of the brand %s{d.Brand}"
                if d.GPKs |> Array.isEmpty |> not then
                    $"with the GPKs %s{codes d.GPKs}"
                if d.HPKs |> Array.isEmpty |> not then
                    $"with the HPKs %s{codes d.HPKs}"
            ]
            |> String.concat " "

        [
            for category, rs in rows |> Array.groupBy _.Category do
                match rs |> Array.map _.Label |> Array.distinct with
                | [| _ |] -> ()
                | labels ->
                    MessageContent.create MessageKind.RuleSetMultipleLabels [ category ] (labels |> String.concat ", ")
                    |> Warning

            for r in rows do
                if indications |> Set.contains r.Indication |> not then
                    MessageContent.create MessageKind.RuleSetUnknownIndication [ r.Category; r.Indication ] ""
                    |> Warning
                elif
                    r.Generic |> String.notEmpty
                    && pairs |> Set.contains (r.Indication, r.Generic) |> not
                then
                    match labelsOf r.Indication r.Generic with
                    | [||] ->
                        MessageContent.create
                            MessageKind.RuleSetUnknownGeneric
                            [ r.Category; r.Indication; r.Generic ]
                            ""
                        |> Warning
                    | labels ->
                        let labels = labels |> String.concat ", "

                        MessageContent.create
                            MessageKind.RuleSetOtherLabel
                            [ r.Category; r.Indication; r.Generic ]
                            labels
                        |> Warning

            for category, indication in rows |> Array.map (fun r -> r.Category, r.Indication) |> Array.distinct do
                yield!
                    doseRules
                    |> Array.filter (fun d -> d.Indication = indication && d.Component |> String.notEmpty)
                    |> Array.distinctBy (fun d -> d.Component, d.Route, d.Form, d.Brand, d.GPKs, d.HPKs)
                    |> Array.filter (hasProduct >> not)
                    |> Array.map (fun d ->
                        MessageContent.create
                            MessageKind.RuleSetNoProduct
                            [ category; indication; d.Component ]
                            (noProduct d)
                        |> Warning
                    )
        ]


    /// Checks the rows against the dose rule data and the products, and returns the warnings. A component has a
    /// product when a product has the component as its generic name, ignoring case, and has the route of the dose
    /// rule, and the form, brand, GPKs and HPKs when the dose rule names them, as the dose rules find their products.
    let checkData routeMapping doseRules (products: ProductComponent[]) rows =
        let hasProduct (d: DoseRuleNames) =
            products
            // The dose rules take only the products whose generic name equals a component, ignoring case only.
            |> Array.filter (_.Generic >> String.equalsCapInsens d.Component)
            |> Product.filter routeMapping d.Route d.Component d.Form d.Brand d.GPKs d.HPKs
            |> Array.isEmpty
            |> not

        rows |> check hasProduct (DoseRuleNames.ofData doseRules)


    /// Replaces each row without a generic by one row per distinct label of the dose rules under its
    /// indication, in the order of the dose rules. A row whose indication no dose rule has stays as it is.
    /// The evaluation does not filter on the indications of a rule set, so only the generics keep a
    /// medication out of a nutrition category.
    let expand (doseRules: DoseRuleNames[]) (rows: RuleSetData[]) =
        rows
        |> Array.collect (fun r ->
            if r.Generic |> String.notEmpty then
                [| r |]
            else
                match
                    doseRules
                    |> Array.filter (fun d -> d.Indication = r.Indication)
                    |> Array.map _.Label
                    |> Array.distinct
                with
                | [||] -> [| r |]
                | labels -> labels |> Array.map (fun l -> { r with Generic = l })
        )


    /// Every nutrition category.
    let categories =
        [|
            NutritionCategory.EnteralFeeding
            NutritionCategory.EnteralSupplement
            NutritionCategory.TPN
            NutritionCategory.Lipid
            NutritionCategory.ElectrolyteGlucose
            NutritionCategory.ContinuousFlush
            NutritionCategory.DiscontinuousFlush
        |]


    /// Every kind of rule set: one for each nutrition category, the emergency list and the standard infusions.
    let kinds =
        [|
            yield! categories |> Array.map RuleSetKind.Nutrition
            RuleSetKind.EmergencyList
            RuleSetKind.StandardInfusions
        |]


    /// Returns the category name of a rule set kind in the rule set data.
    let kindName =
        function
        | RuleSetKind.Nutrition NutritionCategory.EnteralFeeding -> "EnteralFeeding"
        | RuleSetKind.Nutrition NutritionCategory.EnteralSupplement -> "EnteralSupplement"
        | RuleSetKind.Nutrition NutritionCategory.TPN -> "TPN"
        | RuleSetKind.Nutrition NutritionCategory.Lipid -> "Lipid"
        | RuleSetKind.Nutrition NutritionCategory.ElectrolyteGlucose -> "ElectrolyteGlucose"
        | RuleSetKind.Nutrition NutritionCategory.ContinuousFlush -> "ContinuousFlush"
        | RuleSetKind.Nutrition NutritionCategory.DiscontinuousFlush -> "DiscontinuousFlush"
        | RuleSetKind.EmergencyList -> "EmergencyList"
        | RuleSetKind.StandardInfusions -> "StandardInfusions"


    /// Returns the rule set kind of a category name in the rule set data, or None for another name.
    let kindOfName name = kinds |> Array.tryFind (kindName >> (=) name)


    /// Creates a rule set for every kind in the rule set data, with the label of the first rule of the kind and
    /// the rules in their order. Leaves out the rules of a category that is not a rule set category.
    let ofData (rows: RuleSetData[]) =
        rows
        |> Array.groupBy _.Category
        |> Array.choose (fun (name, rs) ->
            kindOfName name
            |> Option.map (fun kind ->
                {
                    Kind = kind
                    Label = rs[0].Label
                    Rows = rs
                }
            )
        )


    /// Returns the distinct category names in the rule set data that are not a rule set category, in their order.
    let unknownCategories (rows: RuleSetData[]) =
        rows
        |> Array.map _.Category
        |> Array.distinct
        |> Array.filter (kindOfName >> Option.isNone)


    /// Returns the rule set of a nutrition category, or None when there is none.
    let tryFind category (sets: RuleSet[]) =
        sets |> Array.tryFind (fun s -> s.Kind = RuleSetKind.Nutrition category)


    /// Returns the rule set of a nutrition category, or None when there is none or when it has no rules, as a
    /// rule set for a patient has when none of its rules apply to the patient.
    let tryFindWithRows category sets =
        sets |> tryFind category |> Option.filter (_.Rows >> Array.isEmpty >> not)


    /// Returns the rule set with only the rows that apply to the patient. A row without a location applies to
    /// every patient, and a row with a location only to a patient at that location. A row without a department
    /// applies to every patient, and a row with a department only to a patient of that department.
    let forPatient (pat: PatientData) (set: RuleSet) =
        { set with
            Rows =
                set.Rows
                |> Array.filter (fun r ->
                    PatientCategory.locationMatches r.Location pat.Location
                    && pat |> PatientData.department |> PatientCategory.departmentMatches r.Department
                )
        }


    /// Returns the distinct non-empty values of a field of the rows, in row order.
    let distinctOf f (rows: RuleSetData[]) =
        rows |> Array.map f |> Array.filter String.notEmpty |> Array.distinct


    /// Whether a list of a rule set allows the name: an empty list allows any name, and names compare
    /// without regard to case.
    let allows (allowed: string[]) name =
        allowed |> Array.isEmpty
        || allowed |> Array.exists (String.equalsCapInsens name)


    /// Returns the nutrition category whose rule set names the indication and allows the generic, or None when
    /// there is none, also when the indication or the generic is missing.
    let nutritionCategoryOf (sets: RuleSet[]) indication generic =
        match indication, generic with
        | Some ind, Some gen ->
            sets
            |> Array.tryPick (fun s ->
                match s.Kind with
                | RuleSetKind.Nutrition category ->
                    if
                        s.Rows |> distinctOf _.Indication |> Array.exists (String.equalsCapInsens ind)
                        && allows (s.Rows |> distinctOf _.Generic) gen
                    then
                        Some category
                    else
                        None
                | _ -> None
            )
        | _ -> None
