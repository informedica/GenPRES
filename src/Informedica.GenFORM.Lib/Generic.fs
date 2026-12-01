namespace Informedica.GenForm.Lib


/// Creates a generic from a label, a form and product ids, and returns the label or the generic name as text.
module Generic =


    let create lbl frm ids : Generic =
        {
            Label = lbl
            Form = frm
            Products = ids
        }


    let toString gen = gen.Label |> GenericLabel.toString


    /// Returns the generic substance name without form or brand, used for lookups such as the G-Standaard.
    let genericName gen = gen.Label |> GenericLabel.genericName
