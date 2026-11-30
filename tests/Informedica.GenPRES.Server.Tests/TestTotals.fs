/// The contract totals data the tests of the server share.
module Informedica.GenPRES.Server.Tests.TestTotals

open Informedica.GenPRES.Shared.Types


/// The norm of a total without a norm: no name and no bounds.
let noNorm: TotalNorm =
    {
        Name = ""
        Min = None
        Max = None
    }
