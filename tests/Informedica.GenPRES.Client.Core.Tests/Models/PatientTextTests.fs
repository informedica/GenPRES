/// The patient as text, in every language: the age by generated cases, the gender word, the patient
/// line and the estimates.
module Informedica.GenPRES.Client.Core.Tests.Models.PatientTextTests

open Informedica.GenPRES.Shared.Localization
open Informedica.GenPRES.Shared.Models
open Informedica.GenPRES.Shared.Types
open Informedica.GenPRES.Shared.Types.PatientData
open Informedica.GenPRES.Client.Core.Models
open Expecto


let toStringTests =
    [
        ([|
            [| "Patient Age day"; "5DXuO"; "6"; "TrLi"; "UeM5DXv"; "Hfz"; "I2ATrL" |]
            [|
                "Patient Age days"
                "fz7qYi"
                "2AurLjDau"
                "3nheM"
                "Qoifz7rY"
                "RbI2"
                "Ecv3nVP"
            |]
            [|
                "Patient Age week"
                "bJ2AUsmjD"
                "cw3nV"
                "ZxQoIgz7"
                "0kRb"
                "NlEcw4n"
                "O8F"
            |]
            [|
                "Patient Age weeks"
                "lfcw4"
                "82ZxRpIg"
                "930k"
                "WtNlFdw"
                "XgO"
                "KhB9tn"
            |]
            [| "Patient Age month"; "hO8G0URp"; "iB9t"; "5CWuOlF"; "6pX"; "TqKiC9"; "gd" |]
            [| "Patient Age months"; "NKiC"; "OL5DXuO"; "ey6"; "1zTrli"; "2m"; "PnHf9" |]
            [| "Patient Age year"; "mUeM5DX"; "nHf"; "aI2ATr"; "bv"; "YwQoH"; "Z" |]
            [| "Patient Age years"; "wQo"; "jRb52A"; "kE"; "7FZTQ"; "8"; "VtNk" |]
         |],
         Spanish,
         (69, 10, 1, 5),
         "69 8, 10 2m, 1 NlEcw4n, 5 RbI2")
        ([|
            [| "Patient Age day"; "XhO8G0xRpJ"; "Ki"; "L5CWuOlFd"; "y"; "ztqKiC9t"; "" |]
            [| "Patient Age days"; "TN"; "UdL5DXuOm"; "H"; "I1zTrliC"; ""; "wPnHfy6" |]
            [|
                "Patient Age week"
                "3mUeM5DXv"
                "Q"
                "RaI2ATrL"
                ""
                "1YwQoHf"
                "2ZjRbI2AUr"
            |]
            [|
                "Patient Age weeks"
                "Y"
                "ZjRb52AU"
                ""
                "N7FZwQo"
                "A8s0jRbJ3A"
                "BVtNkE"
            |]
            [|
                "Patient Age month"
                "8s0kRbJ3"
                ""
                "WgO8FZx"
                "JhB9s0kSbJ"
                "K4CWtN"
                "x5pjgO8GZ"
            |]
            [|
                "Patient Age months"
                ""
                "5pXRO8G"
                "SqKhB9t1kS"
                "TdL4CW"
                "Gey5pXhb8"
                "H1zSq"
            |]
            [| "Patient Age year"; "ey6"; "1zTqKiC9t1"; "2m"; "PnH"; "Qa41zTrKiC"; "Db" |]
            [| "Patient Age years"; "aICz"; ""; "YwP"; "ZjQaI2WTrL"; "Mk"; "N7EYwQnHf" |]
         |],
         English,
         (34, 11, 2, 6),
         "34 aICz, 11 months, 2 Y, 6 TN")
        ([|
            [| "Patient Age day"; "b8s0kR"; "YV"; "ZWgO8"; "p"; "cK4C"; "" |]
            [| "Patient Age days"; "K4"; "x5pXg"; "y"; "lTdL"; ""; "9H1" |]
            [| "Patient Age week"; "Gey6p"; "H"; "u2mU"; ""; "iQa"; "jDb52mUeL5" |]
            [| "Patient Age weeks"; "Q"; "Dbv2"; ""; "rZj"; "sMkDbv"; "fN" |]
            [| "Patient Age month"; "MkEb"; "N7FYw"; "A82ZjRbI"; "BVPM"; "oWQN7FZ"; "pJg" |]
            [|
                "Patient Age months"
                "WgN7F"
                "JhA8s0UR"
                "K4BV"
                "x5oWgO7"
                "ySp"
                "lTcK4C"
            |]
            [| "Patient Age year"; "SMJhB9s0"; "TNK4"; "GAx5pXg"; "H0y"; "u1lTd7"; "vO" |]
            [| "Patient Age years"; "2lTd"; "PmGey5p"; "Q9H"; "Dau2mT"; "EX"; "1YiQa" |]
         |],
         Spanish,
         (0, 6, 2, 1),
         "6 ySp, 2 sMkDbv and 1 cK4C")
        ([|
            [|
                "Patient Age day"
                "sMkEbv"
                "fN71YwQoH"
                "gA82Z"
                "3BVPMkEc"
                "4oWf"
                "RpJgA8s"
            |]
            [|
                "Patient Age days"
                "oWgN7FZTQ"
                "pJhA8"
                "cK4BVtNk"
                ""
                "0ySpJhB"
                "1lTcK4CV"
            |]
            [| "Patient Age week"; "ySMJhB9s0k"; "lT"; "mGdx5pXgO"; "9"; "au1lTd74"; "" |]
            [| "Patient Age weeks"; "u2"; "vPmGey5pX"; "i"; "jDau2mTd"; ""; "71YiQaH" |]
            [|
                "Patient Age month"
                "EyvPnHey6"
                "r"
                "sLjDb52m"
                ""
                "gz7rZTQ"
                "3AUsMjDbv3"
            |]
            [|
                "Patient Age months"
                "A"
                "BUsMkDbv"
                ""
                "LIgA8rZ"
                "MJ3BVsMkEb"
                "zw4oWf"
            |]
            [|
                "Patient Age year"
                "J3BVtMkE"
                ""
                "xRpJDA8"
                "kScKEBVtNk"
                "lFdx4o"
                "8G0yRpJhb"
            |]
            [|
                "Patient Age years"
                ""
                "G0ySpJh"
                "t1lTcK4CVt"
                "uOmGdx"
                "hP9H0ySqJ"
                "iCau1"
            |]
         |],
         Italian,
         (65, 7, 3, 3),
         "65 iCau1, 7 zw4oWf, 3 71YiQaH, 3 1lTcK4CV")
        ([|
            [| "Patient Age day"; "6EXvPnH"; "7rY"; "UsLjDb"; "Vf"; "Igz7r"; "J" |]
            [| "Patient Age days"; "gA7"; "3BUsMk"; "4Y"; "RLIgA"; "S"; "Fcw4" |]
            [| "Patient Age week"; "cJ3BVP"; "dw"; "0xRpJ"; "1"; "OlFd"; "" |]
            [| "Patient Age weeks"; "mF"; "JG0yS"; "w"; "xuOm"; ""; "KiC" |]
            [| "Patient Age month"; "hP9HB"; "i"; "5DXv"; ""; "TrL"; "UeM6DXvPJG" |]
            [| "Patient Age months"; "r"; "eM6E"; ""; "2AU"; "3nVPM6EYvP"; "Qo" |]
            [| "Patient Age year"; "nVfM"; ""; "bJ3"; "cw4nVfNHEY"; "Zx"; "0kSbJ" |]
            [|
                "Patient Age years"
                "xRpIgA8"
                "kScJ3BVs"
                "lFzw"
                "8GAxRpJ"
                "9tn"
                "WuNlFd"
            |]
         |],
         German,
         (86, 2, 1, 3),
         "86 8GAxRpJ, 2 2AU, 1 1, 3 RLIgA")
        ([|
            [|
                "Patient Age day"
                "YhP9HBy"
                "LiCau1lTdL"
                "M5DXvO"
                "z6qYiP9H1"
                "ATrLj"
                "XUeM6DXv"
            |]
            [|
                "Patient Age days"
                "urLjDau2mT"
                "UeM6EX"
                "Hfz71YiQa"
                "I2AUO"
                "v3nVPM6E"
                "wQoI"
            |]
            [|
                "Patient Age week"
                "3nVfM6"
                "QoIgz7rZT"
                "RbJ3A"
                "Ecw4nVfN"
                "FZxR"
                "s0kSbJ3"
            |]
            [|
                "Patient Age weeks"
                "ZxRpIgA8r"
                "0kSMJ"
                "NlFzw4oW"
                "O8GA"
                "B9t0kSc"
                "CWu"
            |]
            [| "Patient Age month"; "9t1kS"; "WuOlFdxr"; ""; "KiC9t1l"; "L5DWuOmFdx"; "" |]
            [| "Patient Age months"; "5D"; "6qkhP9H0y"; "T"; "UeL5DXvO"; ""; "I2zTrLF" |]
            [|
                "Patient Age year"
                "fz6qYic9H"
                "2"
                "3nUeM6DX"
                ""
                "RbI2AUr"
                "Eyv3nVeM6E"
            |]
            [|
                "Patient Age years"
                "b"
                "cv3nVfM6"
                ""
                "0jRbJDA"
                "NkEcwqnVfN"
                "O7FZxQ"
            |]
         |],
         Italian,
         (51, 3, 2, 4),
         "51 O7FZxQ, 3 I2zTrLF, 2 CWu, 4 wQoI")
        ([|
            [| "Patient Age day"; "B9t"; "CWuOlFdx4o"; "pX"; "qKiC9t1lS"; "d"; "ey60XhP9" |]
            [| "Patient Age days"; "L5DxuOmGdx"; "y6"; "zTrKiCau1"; "m"; "nHfy6qYS"; "" |]
            [| "Patient Age week"; "Hf"; "I2ATr"; "v"; "wQ"; "jRLI2"; "k" |]
            [| "Patient Age weeks"; "RbI"; "Ecv3nV"; "FZ"; "s0jRb"; "t"; "gO7F" |]
            [| "Patient Age month"; "NlEcw4"; "O8"; "Bvs0k"; "C"; "pjgO"; "" |]
            [| "Patient Age months"; "Xg"; "KhB9t"; "L"; "y5pX"; ""; "mTd" |]
            [| "Patient Age year"; "TqKiC"; "g"; "hey6"; ""; "u2m"; "vPnHBy6qYh" |]
            [| "Patient Age years"; "2"; "PnHf"; ""; "Dbv"; "EYwQnHfztq"; "rZ" |]
         |],
         German,
         (16, 10, 2, 4),
         "16 Dbv, 10 y5pX, 2 s0jRb, 4 m")
        ([|
            [|
                "Patient Age day"
                "tNlEcw4n"
                ""
                "hBvs0kS"
                "4CwtNlFcw4"
                "5pWgO8"
                "SqJhB930k"
            |]
            [|
                "Patient Age days"
                ""
                "qKhB9tn"
                "dL4CWuNlFd"
                "ey5pXh"
                "1zSqKiB9t"
                "2mTdL"
            |]
            [|
                "Patient Age week"
                "ztqKiC9"
                "mgdL5DWuOm"
                "nhey6q"
                "aH1zTrKiC"
                "bu2mU"
                "YvPnHBy6"
            |]
            [|
                "Patient Age weeks"
                "v2mUe85DXv"
                "wPnHfy"
                "jQaI2zTrL"
                "kDbv3"
                "7EYwQnHf"
                "urZj"
            |]
            [|
                "Patient Age month"
                "1YwQoH"
                "2ZjRbI2AU"
                "sMkEc"
                "fN7FzwQo"
                "gA8s"
                "3BVtnkE"
            |]
            [|
                "Patient Age months"
                "A8s0jRbJ3"
                "BVtNk"
                "oWgO7FZx"
                "pJhB"
                "cK4CVtN"
                "dx5"
            |]
            [|
                "Patient Age year"
                "K4CWt"
                "x5pjgO8G"
                "ySqk"
                "lTd74CW"
                "mGe"
                "9H1ySq"
            |]
            [|
                "Patient Age years"
                "Gey5pXhb"
                "H1zS"
                "u2mTdL5"
                "vPnGey6pXh"
                "iQaH1z"
                "jDbu2mU"
            |]
         |],
         English,
         (81, 11, 3, 6),
         "81 Gey5pXhb, 11 A8s0jRbJ3, 3 v2mUe85DXv, 6 days")
        ([|
            [| "Patient Age day"; "71Yw"; ""; "VsM"; "WfN7FzwQoI"; "Jg"; "K3BVtMkEc" |]
            [| "Patient Age days"; ""; "4BV"; "5oWgO7FZxr"; "sp"; "fcK4CVtNl"; "g" |]
            [|
                "Patient Age week"
                "cK4"
                "dx5pjgO8GZ"
                "0y"
                "1lTdK4CWu"
                "O"
                "P9H1ySqK"
            |]
            [| "Patient Age weeks"; "mGey5pXhb8"; "9H"; "au2mTdL5C"; "X"; "YiQaH1zT"; "" |]
            [| "Patient Age month"; "iQ"; "jDb52mUeL"; "6"; "7rZiQaIC"; ""; "VfN6EYw" |]
            [| "Patient Age months"; "sMkDb"; "f"; "gA8r"; "3BVsM"; "4"; "Rpjg" |]
            [| "Patient Age year"; "oWQN7F"; "pJ"; "cK3BV"; "d"; "0yRp"; "" |]
            [| "Patient Age years"; "yS"; "lTcK4"; "m"; "930y"; ""; "XRO" |]
         |],
         French,
         (46, 7, 3, 1),
         "46 m, 7 gA8r, 3 au2mTdL5C, 1 VsM")
        ([|
            [| "Patient Age day"; "YiQa"; "LjDbu2m"; "M6E"; "z7rZiQ"; "AU"; "nVfN6" |]
            [| "Patient Age days"; "UsMkDbv"; "VfN"; "IgA8rZ"; "J3"; "w4oif"; "x" |]
            [| "Patient Age week"; "4oW"; "RpJgA8"; "Sc"; "Fdx4o"; "G0yRpJhA"; "t1lS" |]
            [|
                "Patient Age weeks"
                "0ySpJh"
                "1lTcK4C"
                "Omgdx5pWgO"
                "P930yS"
                "Ca41lTdK4"
                "DXuOm"
            |]
            [|
                "Patient Age month"
                "au1lTd7"
                "XvOmGe85pX"
                "YiP9H1"
                "LjCau2lTd"
                "M6DXv"
                "z7qYiQ9H"
            |]
            [|
                "Patient Age months"
                "60XvPnGey6"
                "71YiQa"
                "UOLjDbu2m"
                "VeM6E"
                "Ifz7rliQ"
                "J2AU"
            |]
            [|
                "Patient Age year"
                "gz7rZT"
                "3AUsMjDbv"
                "4nVfN"
                "RoIgA7rZ"
                "SbJ3"
                "fcw4oVf"
            |]
            [|
                "Patient Age years"
                "MJ3BVsMkE"
                "zw4oW"
                "ZxRpJgA8"
                "0kSc"
                "NlFd74o"
                "O8G"
            |]
         |],
         Spanish,
         (67, 7, 3, 0),
         "67 NlFd74o, 7 Ifz7rliQ, 3 Ca41lTdK4")
        ([|
            [|
                "Patient Age day"
                ""
                "DXvOmGe"
                "qYiP9H1ySq"
                "rL"
                "eM6DXvPmG"
                "fz7qYiQ9H1"
            |]
            [| "Patient Age days"; "M"; "z71Y"; ""; "nVe"; "oIfz7rliQa"; "bJ" |]
            [| "Patient Age week"; "Igz7"; ""; "w4n"; "xRoIgA7rZj"; "ke"; "lfcw4oVfN" |]
            [| "Patient Age weeks"; ""; "Fcw"; "GZxRpjgA8s"; "t0"; "uNlFd74oW"; "h" |]
            [|
                "Patient Age month"
                "OlF"
                "P8G0yRpJhb"
                "C9"
                "ZWuOmFdx5"
                "0"
                "NKiCat1l"
            |]
            [| "Patient Age months"; "XhP9H0ySqJ"; "Ki"; "L5DXROmGe"; "y"; "zTrLiCau"; "" |]
            [| "Patient Age year"; "Tr"; "UeM6DXvPJ"; "H"; "I2AUrLjD"; ""; "wQoIfz7" |]
            [|
                "Patient Age years"
                "3nVPM6EYv"
                "Q"
                "RbJ2AUsM"
                ""
                "FZxQoIg"
                "s0kRbJ3XUs"
            |]
         |],
         French,
         (33, 2, 2, 2),
         "33 RbJ2AUsM, 2 L5DXROmGe, 2 GZxRpjgA8s, 2 days")
        ([|
            [| "Patient Age day"; "uOlFd"; "hP8G0yRp"; "ic9t"; "5ZWuOmF"; "60X"; "TqKiCa" |]
            [| "Patient Age days"; "qXhP930y"; "rKiC"; "eL5DXRO"; "fy6"; "2zTrLi"; "3m" |]
            [| "Patient Age week"; "ATrL"; "XUeM6DX"; "KHf"; "LI2AUr"; "bv"; "YwQoi" |]
            [| "Patient Age weeks"; "v3nVPM6"; "wQo"; "jRbJ2A"; "kE"; "7FZxQ"; "8" |]
            [| "Patient Age month"; "FZx"; "s0kSbJ"; "tN"; "gO82Z"; "h"; "4CWQ" |]
            [| "Patient Age months"; "B9t0kS"; "CW"; "pXhO8"; "q"; "dL5C"; "ey6pXhP" |]
            [|
                "Patient Age year"
                "L5DWuOmFd"
                "y6qXhP9G0y"
                "zTNKiC"
                "mUOL5DXuO"
                "nHBy6"
                "aI1zTrLi"
            |]
            [|
                "Patient Age years"
                "Hfy6qYSP9H"
                "I2zTrL"
                "v3mUeMGDX"
                "wQnHf"
                "jRaI2ATr"
                "kEbv"
            |]
         |],
         Spanish,
         (98, 3, 3, 4),
         "98 jRaI2ATr, 3 dL5C, 3 7FZxQ, 4 2zTrLi")
        ([|
            [| "Patient Age day"; "I"; "8s0kSbJ3"; ""; "WgO82Zx"; "JhB930kScJ"; "K4CWtN" |]
            [|
                "Patient Age days"
                "hB9t0kSc"
                ""
                "5pXhO8G"
                "SqKiB9t1kS"
                "TdL5CW"
                "Gey6pXhP8"
            |]
            [|
                "Patient Age week"
                ""
                "ey60XhP"
                "1zTNKiCat1"
                "2mUOL5"
                "PnHey6qYh"
                "QaI1z"
            |]
            [| "Patient Age weeks"; "nHfy6qY"; "aI2zTrLFCa"; "bv"; "YwQnHfz6q"; "Z"; "Mk" |]
            [| "Patient Age month"; "jRLI"; ""; "7Fz"; "8sZjRbJ2AU"; "Vt"; "WgN7FZTQo" |]
            [| "Patient Age months"; ""; "gO7"; "hB8s0kRbJ3"; "4C"; "5pWgO8FZx"; "S" |]
            [|
                "Patient Age year"
                "pjg"
                "qJhB9t0kSc"
                "dK"
                "ex5pXRO8G"
                "1"
                "2lTdL4CW"
            |]
            [| "Patient Age years"; "zSqKiB9t1V"; "mT"; "nGey6pXhP"; "K"; "xu2mUdL5"; "" |]
         |],
         Dutch,
         (63, 10, 3, 4),
         "63 mT, 10 gO7, 3 aI2zTrLFCa, 4 days")
        ([|
            [| "Patient Age day"; "Z"; "MkEy"; ""; "A8s"; "BVtMkEc63n"; "oW" |]
            [| "Patient Age days"; "VtNk"; "WgO7FZx"; "JhB"; "K4CV"; "x5ZWgO8"; "ySM" |]
            [|
                "Patient Age week"
                "5pWgO"
                "SqJhB9t0"
                "TdK4"
                "Gex5pXR"
                "H1y"
                "u2lTdL"
            |]
            [| "Patient Age weeks"; "1zSqKiB9"; "2mTd"; "PJGey6p"; "QKH"; "Dxu2mU"; "EX" |]
            [| "Patient Age month"; "bu2m"; "YvPnHBy"; "ZiQ"; "MjDbv2"; "N6"; "A7rZj" |]
            [| "Patient Age months"; "7EYwQnH"; "urZ"; "vsMkEb"; "if"; "IgA8s"; "J" |]
            [| "Patient Age year"; "gA8"; "3BVtnk"; "4o"; "RpJhA"; "S"; "Fdx5" |]
            [| "Patient Age years"; "cK4CVt"; "dx"; "0ySqJ"; "1"; "OmGA"; "" |]
         |],
         German,
         (83, 11, 3, 3),
         "83 1, 11 if, 3 QKH, 3 K4CV")
        ([|
            [| "Patient Age day"; "Db"; "EYvPnHBy6"; "r"; "sMjDbv2m"; ""; "gA7rZjQ" |]
            [|
                "Patient Age days"
                "NHEYwQnHf"
                "A"
                "BvsMkEbv"
                ""
                "pIgA82Z"
                "cJ3BVPMkEc"
            |]
            [| "Patient Age week"; "J"; "K3BVtMkE"; ""; "yRpJhA8"; "lScK4BVtNH"; "IFdx5o" |]
            [|
                "Patient Age weeks"
                "fcK4CVtN"
                ""
                "G0ySqJh"
                "t1lTNK4CWt"
                "uOmGAx"
                "hP9HBySqK"
            |]
            [|
                "Patient Age month"
                ""
                "P9H1ySq"
                "Cau2lTdLFC"
                "DXvPmG"
                "qYiQ9H1zS"
                "rLjDa"
            |]
            [|
                "Patient Age months"
                "YiQaH1z"
                "LjDxu2mUdL"
                "M6EyvP"
                "z7rliQaI1"
                "AUsLj"
                "nVfM6EYw"
            |]
            [|
                "Patient Age year"
                "UsMjDbvpmU"
                "VfN6EY"
                "IgA7rZjQa"
                "J"
                "w4oVfN7E"
                "xRpIgA8rZ"
            |]
            [| "Patient Age years"; ""; "Rpj"; "Sc63BVtMkE"; "Fd"; "G0xRpJDA8"; "t" |]
         |],
         Dutch,
         (49, 6, 2, 5),
         "49 Rpj, 6 LjDxu2mUdL, 2 weeks, 5 A")
        ([|
            [| "Patient Age day"; "vO"; "iP9H1"; "j"; "GDXv"; ""; "urL" |]
            [| "Patient Age days"; "qYiQK"; "r"; "eM6E"; ""; "2AU"; "3nVfM6EYSP" |]
            [| "Patient Age week"; "A"; "nVfN"; ""; "bJ3"; "cw4oVfN7EY"; "Zx" |]
            [| "Patient Age weeks"; "w4oi"; ""; "kSc"; "lFdw4oWQN7"; "8G"; "9t1kScKEB" |]
            [|
                "Patient Age month"
                "G0yRpJh"
                "t1l"
                "uOmFdx"
                "hP9G0yS"
                "iCw"
                "5DxuOm"
            |]
            [| "Patient Age months"; "Ca41lTdK"; "DXuO"; "qYhP9HB"; "rLi"; "eM5DXv"; "fz" |]
            [| "Patient Age year"; "M6DX"; "z7qYiQ9"; "AUr"; "nheM6E"; "oi"; "b52AU" |]
            [| "Patient Age years"; "Ifz7rZi"; "J2A"; "w3nVf9"; "xQ"; "kRbJ3"; "l" |]
         |],
         German,
         (14, 7, 3, 6),
         "14 xQ, 7 rLi, 3 lFdw4oWQN7, 6 days")
        ([|
            [|
                "Patient Age day"
                "8G0yRpJhA"
                "9t1lS"
                "WuOmFdx5"
                "XhPJ"
                "KiCwt1l"
                "L5D"
            |]
            [|
                "Patient Age days"
                "iCat1"
                "5DXuOmGA"
                "6qYh"
                "TrLiCau"
                "UeM5DXvOmG"
                "Hfz6qY"
            |]
            [|
                "Patient Age week"
                "eM6DXvPm"
                "fz7qYiQ9H"
                "2"
                "3nheM6EX"
                ""
                "RbI2AUs"
            |]
            [|
                "Patient Age weeks"
                "oIfz7rliQ"
                "b"
                "cw3nVf96"
                ""
                "0kRbJ3A"
                "NlEcw4nVfN"
            |]
            [|
                "Patient Age month"
                "k"
                "lfcw4oVf"
                ""
                "9s0kScJ"
                "WtNlFzw4oW"
                "XgO8GA"
            |]
            [|
                "Patient Age months"
                "uNlFd74o"
                ""
                "iB9t1kS"
                "5CWuOlFdxr"
                "6pXhP8"
                "tqKiC9t1l"
            |]
            [|
                "Patient Age year"
                ""
                "NKiCat1"
                "dL5DXuOmGd"
                "ey6qkh"
                "1zTrliCau"
                "2mUe8"
            |]
            [|
                "Patient Age years"
                "zTrLiCa"
                "mUeM5DXvpm"
                "nHfz6q"
                "aI2ATrLjd"
                "bv3nU"
                "YwQoHfz7"
            |]
         |],
         English,
         (80, 2, 3, 2),
         "80 zTrLiCa, 2 uNlFd74o, 3 oIfz7rliQ, 2 iCat1")
        ([|
            [| "Patient Age day"; "0ke"; "Nlfcw4"; "O8"; "B9s0k"; "C"; "pXgO" |]
            [| "Patient Age days"; "WuNlFd"; "Xh"; "KiB9t"; "L"; "yspX"; "" |]
            [| "Patient Age week"; "60"; "TqKiC"; "U"; "Hey6"; ""; "v2m" |]
            [| "Patient Age weeks"; "2zTrL"; "3"; "QnHf"; ""; "ebv"; "1YwQoHfz7q" |]
            [| "Patient Age month"; "b"; "YwQo"; ""; "MkE"; "N7FZwQoIgz"; "A8" |]
            [| "Patient Age months"; "7FZx"; ""; "VtN"; "WgO8FZxRoI"; "Jh"; "K4CWtNlFc" |]
            [| "Patient Age year"; ""; "4CW"; "5pXgO8G0xR"; "Sq"; "TdL4CWuol"; "G" |]
            [| "Patient Age years"; "dL5"; "ey6pXh"; "1z"; "2mU"; "Pnhey6"; "Qa" |]
         |],
         French,
         (0, 3, 3, 0),
         "3 VtN, 3 QnHf")
        ([|
            [|
                "Patient Age day"
                "Ebv3nheM6E"
                "FYwQoi"
                "sZjRb52AU"
                "tMkEc"
                "gN7FZwQo"
                "hA8s"
            |]
            [|
                "Patient Age days"
                "O7FZxQ"
                "b8s0kRbJ3"
                "YVtNl"
                "ZWgO8FZx"
                "pJhB"
                "cK4CwtN"
            |]
            [|
                "Patient Age week"
                "JhB930kSc"
                "K4CWt"
                "x5pXgO8G"
                "ySqK"
                "lTdL4CW"
                "mGe"
            |]
            [|
                "Patient Age weeks"
                "TdL5C"
                "Gey6pXhP"
                "H1zT"
                "u2mgdL5"
                "vPn"
                "iQa41z"
            |]
            [|
                "Patient Age month"
                "PnHey6qY"
                "QaI1"
                "Dbv2mUe"
                "EYw"
                "rZjQaI"
                "sMkDbv3mU"
            |]
            [| "Patient Age months"; ""; "M"; "N71YwQoH"; ""; "BVPMkEc"; "oWfN7FZwQo" |]
            [| "Patient Age year"; "V"; "WgN7FZTQ"; ""; "K4BVtNk"; "x5oWgO7FZx"; "ySpJhB" |]
            [|
                "Patient Age years"
                "5pWgO8FZ"
                ""
                "TNK4CWt"
                "GAx5pXgO8G"
                "H0ySqK"
                "u1lTd74CW"
            |]
         |],
         English,
         (65, 10, 3, 1),
         "65 5pWgO8FZ, 10 months, 3 TdL5C, 1 Ebv3nheM6E")
        ([|
            [| "Patient Age day"; "vPnHey6qkh"; "iQ"; "jDbv2mUe8"; "6"; "7rZjQaI2"; "" |]
            [| "Patient Age days"; "rZ"; "sMkebv3nU"; "f"; "gA82ZjRb"; ""; "4oWfN7F" |]

            [| "Patient Age week"; "BVtMkEc63"; "o"; "pJhA"; ""; "dx5"; "0ySp" |]
            [| "Patient Age weeks"; "x5ZWgO"; "yS"; "lTNK4"; "m"; "9H0y"; "" |]
            [| "Patient Age month"; "H1"; "u2lTd"; "v"; "iQ9H"; ""; "60X" |]
            [| "Patient Age months"; "Dxu2m"; "E"; "rYiQ"; ""; "fM6"; "gz7rZiQaI2" |]
            [| "Patient Age year"; "N"; "A7rZ"; ""; "YVf"; "LIgA8rZjRa"; "MJ" |]
            [| "Patient Age years"; "IgA8"; ""; "w4o"; "xRpJDA8s0j"; "kS"; "lFdx4oWga" |]
         |],
         French,
         (30, 11, 4, 2),
         "30 w4o, 11 rYiQ, 4 lTNK4, 2 f")
        ([|
            [|
                "Patient Age day"
                "9H1ySq"
                "au2lTdL4C"
                "XvPmG"
                "YiQ9H1"
                "Ljdau2mTd"
                "M60Xv"
            |]
            [|
                "Patient Age days"
                "jDau2mU"
                "6EXvPnHey6"
                "7rYiQa"
                "UsLjDb52m"
                "VfM6E"
                "Igz7rZiQ"
            |]
            [|
                "Patient Age week"
                "fN6EYwPnHf"
                "gA7rZj"
                "3XUsMkDbv"
                "4YVfN"
                "RLIgA8rZ"
                "SbJ3"
            |]
            [|
                "Patient Age weeks"
                "pIgA82"
                "cJ3BVPMkE"
                "dw4oW"
                "0xRpJgA8"
                "1kSc"
                "OlFdx4o"
            |]
            [|
                "Patient Age month"
                "lScK4BVtN"
                "IFdx5"
                "JG0ySpJh"
                "wt1l"
                "WuOmGdx"
                "XhP"
            |]
            [|
                "Patient Age months"
                "uOmGA"
                "hP9HBySq"
                "iCau"
                "5DXvOmG"
                "6qY"
                "TrLjCa"
            |]
            [| "Patient Age year"; "qYiQ9H1z"; "rLjD"; "eM6EXvP"; "fz7"; "2AUOLj"; "3n" |]
            [| "Patient Age years"; "AUsL"; "nVfM6EY"; "oIg"; "bJ3AUs"; "cw"; "ZxRoI" |]
         |],
         Italian,
         (96, 6, 3, 5),
         "96 ZxRoI, 6 TrLjCa, 3 OlFdx4o, 5 Igz7rZiQ")
        ([|
            [| "Patient Age day"; ""; "OIF"; "PJG0ySpJhB"; "C9"; "DWuOmgdx5"; "q" |]
            [|
                "Patient Age days"
                "XuO"
                "YhP9H0ySqK"
                "Li"
                "M5DXvOmGe"
                "z"
                "WTrLjCau"
            |]
            [| "Patient Age week"; "tqYiQ9H1zS"; "ur"; "UeM6EXvPn"; "H"; "I2AUOLjD"; "" |]
            [| "Patient Age weeks"; "2A"; "3nVfM6EYS"; "Q"; "RbJ3AUsM"; ""; "FZxRoIg" |]
            [|
                "Patient Age month"
                "cw4oVfN7E"
                "Z"
                "0kSMJ3BV"
                ""
                "O8GZxRp"
                "B9t0kScK3B"
            |]
            [| "Patient Age months"; "8"; "9t1kScKE"; ""; "XhP"; "KiC9t1lScK"; "" |]
            [| "Patient Age year"; "iC"; "5DxuO"; "6"; "TrKi"; ""; "Hfy" |]
            [| "Patient Age years"; "eM5DX"; "f"; "2ATr"; ""; "QoH"; "RLI2AUrLjD" |]
         |],
         Dutch,
         (61, 2, 3, 0),
         "61 f, 2 9t1kScKE, 3 3nVfM6EYS")
        ([|
            [| "Patient Age day"; "Ecw4YVf"; "FZx"; "s0kSMJ"; "tN"; "gO8GZ"; "h" |]
            [| "Patient Age days"; "O8G"; "B9t1kS"; "CW"; "pXhP8"; "q"; "dL5Z" |]
            [| "Patient Age week"; "KiCwt1"; "L5"; "y6qXh"; "z"; "mUeL"; "" |]
            [|
                "Patient Age weeks"
                "UeM5DXvOm"
                "Hfz6q"
                "I2ATrLjC"
                "v3nUeM6DX"
                "wQKHf"
                "jRLI2AUr"
            |]
            [|
                "Patient Age month"
                "Qoifz7rYiQ"
                "RbI2AU"
                "Ecv3nVPM6"
                "FZwQo"
                "s0jRbJDA"
                "tNkE"
            |]
            [|
                "Patient Age months"
                "0kRbJ3"
                "NlEcw4nVf"
                "O8FZx"
                "Bvs0kSbJ"
                "CwtN"
                "pjgO8GZ"
            |]
            [|
                "Patient Age year"
                "WtNlFdw4o"
                "XgO8G"
                "KhB9tnkS"
                "L4CW"
                "y5pXhO8"
                "zSq"
            |]
            [|
                "Patient Age years"
                "6pXhP"
                "tqKiC9t1"
                "gdL5"
                "hey6qXh"
                "H1z"
                "u2mUOL"
            |]
         |],
         Italian,
         (82, 2, 2, 6),
         "82 u2mUOL, 2 pjgO8GZ, 2 jRLI2AUr, 6 dL5Z")
        ([|
            [|
                "Patient Age day"
                "wQoHfz7"
                "jRbI2AUOLj"
                "kEcv3n"
                "7FZwQoICz"
                "8"
                "VtNkEcw3"
            |]
            [|
                "Patient Age days"
                "s0kRbJ3AUs"
                ""
                "gOI"
                "hBvs0kSbJ3"
                "4C"
                "5pWgO8GZx"
            |]
            [| "Patient Age week"; ""; "pXg"; "qKhB9tnkSc"; "dL"; "ey5pXhO8G"; "1" |]
            [|
                "Patient Age weeks"
                "ysp"
                "ztqKiC9t1l"
                "mg"
                "nGey6qXhP"
                "a"
                "bu2mUOL5"
            |]
            [| "Patient Age month"; "I1zTrliCau"; "v2"; "wPnHfy6qY"; "j"; "kDbv3mUe"; "" |]
            [| "Patient Age months"; "eb"; "1YwQoHfz7"; "r"; "sMkEyv3n"; ""; "gA8smjR" |]
            [|
                "Patient Age year"
                "N7FZwQoIg"
                "A"
                "BVtNkEcw"
                ""
                "pJhB8s0"
                "cK4CVtNlEc"
            |]
            [|
                "Patient Age years"
                "J"
                "K4CWtNlF"
                ""
                "ySqkhB9"
                "lTd74CWuNl"
                "mGex5p"
            |]
         |],
         Dutch,
         (47, 3, 4, 0),
         "47 K4CWtNlF, 3 1YwQoHfz7, 4 ztqKiC9t1l")
        ([|
            [| "Patient Age day"; "aI1zTrKi"; "bv2m"; "YwPnHfy"; "ZjQ"; "MGDbv3"; "NH" |]
            [| "Patient Age days"; "kebv"; "7EYwQoH"; "8rZ"; "VsMkEy"; "Wf"; "JgA8s" |]
            [| "Patient Age week"; "gN7FZwQ"; "hA8"; "4BVtNk"; "ro"; "spJhB"; "f" |]
            [| "Patient Age weeks"; "pJh"; "cK4Cwt"; "dx"; "0ySqk"; "1"; "OmGe" |]
            [| "Patient Age month"; "lTdL4C"; "mG"; "9H1zS"; "a"; "XvPn"; "" |]
            [| "Patient Age months"; "vP"; "iQa41"; "j"; "6EYv"; ""; "UsM" |]
            [|
                "Patient Age year"
                "rZjQa"
                "sMkDbv3m"
                "fN7E"
                "gA8rZ"
                "3BvsMkEb"
                "4oif"
            |]
            [|
                "Patient Age years"
                "BVPMkE"
                "oWfN7FZwQ"
                "pJgA8"
                "cK3BVtnk"
                "dx4o"
                "0yRpJhA"
            |]
         |],
         Italian,
         (12, 10, 4, 0),
         "12 0yRpJhA, 10 UsM, 4 OmGe")
        ([|
            [|
                "Patient Age day"
                "2lTdL4CW"
                ""
                "c9H1zSq"
                "dau2mTdL5C"
                "DXvPnG"
                "qYiQKH1zT"
            |]
            [|
                "Patient Age days"
                ""
                "YiQaH1z"
                "LjDbu2mUeL"
                "M6EYvP"
                "z7rZiQaIC"
                "AUsMj"
            |]
            [|
                "Patient Age week"
                "7rZjQaI"
                "UsMkDbv3mU"
                "VfN7EY"
                "IgAurZjRa"
                "J3Bvs"
                "w4oifN7F"
            |]
            [|
                "Patient Age weeks"
                "3BVsMkEcv3"
                "4oWfN7"
                "RpJgA8smj"
                "ScK3B"
                "Fdx4oWgN"
                ""
            |]
            [| "Patient Age month"; "dx"; "0yS"; "1lfcK4CVtN"; "Om"; "P930ySqJh"; "C" |]
            [|
                "Patient Age months"
                "9H0"
                "au1lTd74CW"
                "Xv"
                "YiP9H1ySq"
                "L"
                "M6DXvPmG"
            |]
            [| "Patient Age year"; "jDau2mTdL5"; "60"; "71YiQaH1z"; "U"; "VeM6EYvP"; "" |]
            [| "Patient Age years"; "fM"; "gz7rZTQaI"; "3"; "4nVfN6EY"; ""; "SbJ3BUs" |]
         |],
         English,
         (78, 0, 0, 2),
         "78 fM, 2 days")
        ([|
            [| "Patient Age day"; "Fdx5"; ""; "t1l"; "uOmgdx5pWg"; "hP"; "iCat1lTNK" |]
            [| "Patient Age days"; ""; "Cau"; "DXvOmG"; "qY"; "rLjCa"; "eM6DXv" |]
            [| "Patient Age week"; "Ljdau2mT"; "M60X"; "z71YiQa"; "AUr"; "nVeM6E"; "oI" |]
            [| "Patient Age weeks"; "VfM6"; "Igz7rZi"; "J3A"; "w4nVfN"; "xR"; "kebJ3" |]
            [| "Patient Age month"; "RLIgA8r"; "SbJ"; "Fcw4oi"; "GZ"; "t0kSc"; "u" |]
            [| "Patient Age months"; "1kS"; "OlFdx4"; "P8"; "c9t1l"; "Z"; "0XhP" |]
            [| "Patient Age year"; "WuOmGd"; "Xh"; "KiCa4"; "L"; "y6qY"; "" |]
            [| "Patient Age years"; "6q"; "TrLjC"; "U"; "Hfz7"; ""; "v3n" |]
         |],
         Spanish,
         (98, 6, 3, 2),
         "98 years, 6 Z, 3 xR, 2 rLjCa")
        ([|
            [|
                "Patient Age day"
                "xRoIgA8rZ"
                "k"
                "lFcw4oif"
                ""
                "9t0kSc6"
                "WuNlFdw4oW"
            |]
            [| "Patient Age days"; "t"; "uOlFdx4o"; ""; "ic9t1lS"; "5ZWuOmFdx5"; "6pXhP9" |]
            [|
                "Patient Age week"
                "DWuOmgdx"
                ""
                "rKiCa41"
                "eL5DXuOmGe"
                "fy6qYh"
                "2zTrLiCau"
            |]
            [|
                "Patient Age weeks"
                ""
                "WTrLjCa"
                "XUeM6DXvPm"
                "KHfz7q"
                "aI2AUrLjD"
                "bv3nh"
            |]
            [|
                "Patient Age month"
                "I2AUOLj"
                "v3nVPM6EYv"
                "wQoIfz"
                "jRbJ2AUsm"
                "kEcw3"
                "7FZxQoIg"
            |]
            [|
                "Patient Age months"
                "Ecw4nVfN6E"
                "FZxRoI"
                "s0kSbJ3BU"
                "tNlFc"

                "gO82ZxRp"
                "hB93"
            |]
            [|
                "Patient Age year"
                "O8GZxR"
                "B9t0kScK3"
                "CWuNl"
                "pXhO8G0U"
                "qKiB"
                "dL5CWuO"
            |]
            [|
                "Patient Age years"
                "KiC9t1lSc"
                "L5DWuOmFdx"
                "y6"
                "zTNKiCat1"
                "m"
                "nHey6qYh"
            |]
         |],
         English,
         (63, 8, 0, 1),
         "63 KiC9t1lSc, 8 Ecw4nVfN6E, 1 xRoIgA8rZ")
        ([|
            [| "Patient Age day"; "bI2AU"; "c"; "ZwQo"; ""; "NkE"; "a7FZxQoIgz" |]
            [| "Patient Age days"; "H"; "IFZx"; ""; "VtN"; "WgO82ZxRpI"; "Jh" |]
            [| "Patient Age week"; "gO8G"; ""; "4CW"; "5pXhO8G0UR"; "Sq"; "TdL5CWuOl" |]
            [| "Patient Age weeks"; ""; "dL5"; "ey60XhP9G0"; "1z"; "2mUdL5DXu"; "P" |]
            [| "Patient Age month"; "mUe"; "nHfy6qYSP9"; "aI"; "bv3mU"; "Y"; "Zj" |]
            [| "Patient Age months"; "wQKH"; "jRLI2AU"; "kEy"; "7FYwQo"; "8s"; "VtMkE" |]
            [| "Patient Age year"; "s0jRbJD"; "tNk"; "gO7FZx"; "hB"; "4CVtN"; "5" |]
            [| "Patient Age years"; "Cwt"; "pjgO8G"; "qJ"; "dK4CW"; "e"; "1ySq" |]
         |],
         Spanish,
         (29, 2, 3, 5),
         "29 e, 2 8s, 3 2mUdL5DXu, 5 WgO82ZxRpI")
        ([|
            [| "Patient Age day"; "2mUeL"; "PnHfy6qY"; "QaI2"; "Dbv3mUe"; "EYw"; "rZjdaI" |]
            [| "Patient Age days"; "YwQKHfz7"; "ZjRL"; "MkEbv3n"; "N7F"; "A8sZjR"; "BV" |]
            [|
                "Patient Age week"
                ""
                "VtNkEcw"
                "WgO7FZxQoI"
                ""
                "K4YVtNl"
                "x5ZWgO8FZx"
            |]
            [|
                "Patient Age weeks"
                "4"
                "5pWgO8GZ"
                ""
                "TdK4CWQ"
                "Gex5pXRO8G"
                "H1ySqK"
            |]
            [|
                "Patient Age month"
                "ey5pXhO8"
                ""
                "2mTdL5C"
                "PJGey6pXhP"
                "QKH1zT"
                "Dxu2mUdL5"
            |]
            [|
                "Patient Age months"
                ""
                "bu2mUOL"
                "YvPnHBy6qY"
                "ZiQaIC"
                "MjDbv2mUe"
                "N6EYw"
            |]
            [|
                "Patient Age year"
                "kDbv3mU"
                "HEYwQnHfz6"
                "urZjRa"
                "vsMkEbv3n"
                "VfN7F"
                "IgA82ZjR"
            |]
            [|
                "Patient Age years"
                "fN7FzwQoIf"
                "gA8smj"
                "3BVtMkEcw"
                "4oWgN"
                "RpJhA8s0"
                "ScK4"
            |]
         |],
         Italian,
         (94, 4, 0, 5),
         "94 ScK4, 4 N6EYw, 5 BV")
        ([|
            [| "Patient Age day"; "G"; "H1"; "u2WTd"; "v"; "iQKH"; "" |]
            [| "Patient Age days"; "Qa"; "Dbu2m"; "E"; "rZiQ"; ""; "fN6" |]
            [| "Patient Age week"; "MGDbv"; "N"; "AurZ"; ""; "oVf"; "pIgA82ZjRb" |]
            [| "Patient Age weeks"; "W"; "JgA8"; ""; "x4o"; "yRpJhA8s0U"; "VS" |]
            [| "Patient Age month"; "spJh"; ""; "Fdx"; "G0ySMJhB9s"; "t1"; "uOmGAx5pX" |]
            [| "Patient Age months"; ""; "OmG"; "P9H1ySqKEB"; "Ca"; "DXvPmGey5"; "q" |]
            [|
                "Patient Age year"
                "XvP"
                "YiQaH1zTqK"
                "Lj"
                "M6EyvPnHe"
                "z"
                "AUsLjDbv"
            |]
            [| "Patient Age years"; "7rZiQaICzT"; "Us"; "VfN6EYwqn"; "I"; "J3BU"; "" |]
         |],
         German,
         (14, 10, 3, 4),
         "14 I, 10 Ca, 3 x4o, 4 rZiQ")
        ([|
            [|
                "Patient Age day"
                "yspJhB"
                "lScK4CVtN"
                "mFdx5"
                "9G0ySMJh"
                "at1l"
                "XuOmGdx"
            |]
            [|
                "Patient Age days"
                "u1lTdK4CW"
                "vOmGe"
                "iP9H1ySq"
                "FCau"
                "GDXvPmG"
                "tqY"
            |]
            [|
                "Patient Age week"
                "DXvPn"
                "qYiQKH1z"
                "rLjD"
                "eM6EyvP"
                "fz7"
                "2AUsLj"
            |]
            [| "Patient Age weeks"; "z7rZiQaI"; "AUsM"; "nVfN6EY"; "oIg"; "bJ3BUs"; "cw" |]
            [| "Patient Age month"; "J3Bv"; "w4oifN7"; "xRp"; "kScJ3B"; "lF"; "8G0xR" |]
            [|
                "Patient Age months"
                "Fdx4oWg"
                "G0yRpJhA8s"
                "t1lScK"
                "uOmFdx5"
                "hPJG0ySpJh"
                "iCwt1l"
            |]
            [|
                "Patient Age year"
                "P930ySqJ"
                ""
                "DXuOmGA"
                "qYhP9HBySq"
                "rLiCau"
                "eM5DXvOmG"
            |]
            [|
                "Patient Age years"
                ""
                "M6DXvPm"
                "z7qYiQ9H1z"
                "AurLjD"
                "nheM6EXvP"
                "oifz7"
            |]
         |],
         Italian,
         (79, 11, 4, 6),
         "79 oifz7, 11 iCwt1l, 4 cw, 6 tqY")
        ([|
            [| "Patient Age day"; "bJ"; "cw4oVfN7F"; "Z"; "0kScJ3BV"; ""; "O8G0xRp" |]
            [|
                "Patient Age days"
                "lFdx4oWgN"
                "8"
                "9t1lScK4"
                ""
                "XhPJG0y"
                "KiCwt1lTcK"
            |]
            [| "Patient Age week"; "h"; "iCat1lTN"; ""; "6qYhP9H"; "TrLiCau1lT"; "Ue" |]
            [| "Patient Age weeks"; "rLjC"; "eM6DX"; "f"; "2Aur"; ""; "QoH" |]
            [| "Patient Age month"; "nVeM6"; "o"; "bJ2A"; ""; "ZxQ"; "0kRbJ3AUsM" |]
            [| "Patient Age months"; "x"; "kebJ"; ""; "82Z"; "9s0kScJ3BV"; "Wt" |]
            [| "Patient Age year"; "t0kS"; ""; "hO8"; "iB9t1kScKE"; "5C"; "6pXhP8G0y" |]
            [| "Patient Age years"; ""; "0Xh"; "qKiCat1lTc"; "dL"; "ey6qkhP9H"; "1" |]
         |],
         German,
         (45, 6, 4, 1),
         "45 dL, 6 82Z, 4 2Aur, 1 0kScJ3BV")
        ([|
            [|
                "Patient Age day"
                "3n"
                "QoIfz"
                "RbJ2AUsL"
                "Ecw3"
                "FZxQoIg"
                "s0kRbJ3A"
            |]
            [|
                "Patient Age days"
                "ZxroIgA7rZ"
                "0kebJ3"
                "Nlfcw4oVf"
                "O8FZx"
                "B9s0kSMJ"
                "CWtN"
            |]
            [|
                "Patient Age week"
                "9t0kSc"
                "WuNlFdw4o"
                "XhO8G"
                "KiB9t1kS"
                "L5CW"
                "yspXhP8"
            |]
            [|
                "Patient Age weeks"
                "5ZWuOmFdx"
                "6pXhP"
                "TqKiCwt1"
                "UdL5"
                "Hey6qkh"
                "I1z"
            |]
            [|
                "Patient Age month"
                "fy6qY"
                "2zTrLiCa"
                "3mUe"
                "qnHfz6q"
                "daI"
                "ebv3nU"
            |]
            [| "Patient Age months"; "aI2AUrLj"; "bv3n"; "YwQoifz"; "ZjR"; "MkEcv3"; "N7" |]
            [| "Patient Age year"; "kEcw"; "7FZxQoI"; "8s0"; "VtNlEc"; "Wg"; "JhB9s" |]
            [| "Patient Age years"; "gO82ZxR"; "hB9"; "4CWQNl"; "5p"; "SqKhB"; "T" |]
         |],
         English,
         (10, 8, 1, 0),
         "10 gO82ZxR, 8 aI2AUrLj, 1 9t0kSc")
        ([|
            [| "Patient Age day"; "Hfy"; "I2zTrLiCau"; "vp"; "wqnHfz6qY"; "j"; "kDbv3nUe" |]
            [| "Patient Age days"; "RaI2AurLjD"; "Eb"; "FYwQoifz7"; "s"; "tMkEcv3n"; "" |]
            [| "Patient Age week"; "Nk"; "a7FZxQoIg"; "b"; "YVtNlEcw"; ""; "pJhBvs0" |]
            [|
                "Patient Age weeks"
                "WgO82ZxRp"
                "J"
                "K4CWtNlF"
                ""
                "ySqKhB9"
                "lTdL4CWuol"
            |]
            [|
                "Patient Age month"
                "S"
                "TdL5CWuO"
                ""
                "H1zTqKi"
                "u2mgdL5DWu"
                "vPnhey"
            |]
            [|
                "Patient Age months"
                "2mUdL5DX"
                ""
                "QaI1zTr"
                "Dbv2mUe85D"
                "EYwPnH"
                "rZjQaI2zT"
            |]
            [| "Patient Age year"; ""; "Z"; "Mkeb"; ""; "A82"; "BVsMkEcv3n" |]
            [| "Patient Age years"; "8"; "VtMk"; ""; "JhA"; "K4BVtNkEcw"; "x5" |]
         |],
         French,
         (75, 4, 0, 3),
         "75 years, 4 QaI1zTr, 3 FYwQoifz7")
        ([|
            [| "Patient Age day"; "VSq"; "WTdL5C"; "mG"; "9H1zt"; "a"; "XvPn" |]
            [| "Patient Age days"; "u2mUdL"; "vP"; "iQaI1"; "j"; "6EYw"; "" |]
            [| "Patient Age week"; "EY"; "rZjda"; "s"; "fN71"; ""; "3BV" |]
            [| "Patient Age weeks"; "A8sZj"; "B"; "oWgN"; "pJhA8s0"; "cK4"; "dx5o" |]
            [|
                "Patient Age month"
                "K4YVtN"
                "x5ZWgO8FZ"
                "ySMJh"
                "lTcK4CWt"
                "mGdx"
                "9H0ySqk"
            |]
            [|
                "Patient Age months"
                "Gex5pXRO8"
                "H1ySq"
                "u2lTdL4C"
                "vPmG"
                "iQ9H1zS"
                "jda"
            |]
            [|
                "Patient Age year"
                "QKH1z"
                "Dxu2mUdL"
                "EXvP"
                "rYiQa41"
                "sLj"
                "fM6EYS"
            |]
            [| "Patient Age years"; "MjDbv2mU"; "N6EY"; "A7rZjQa"; "BUs"; "YVfN7E"; "LI" |]
         |],
         Spanish,
         (96, 4, 0, 2),
         "96 YVfN7E, 4 iQ9H1zS, 2 6EYw")
        ([|
            [|
                "Patient Age day"
                "cK4YVtNlEc"
                "dx5ZWg"
                "0ySpJhB9s"
                "1lTcK"
                "OmGdx5pj"
                "P9H0"
            |]
            [| "Patient Age days"; "mG"; "9H1ySqKhB"; "a"; "Xv"; "Yic9H1zSq"; "L" |]

            [|
                "Patient Age week"
                "iQK"
                "jDau2mUdL5"
                "6E"
                "7rYiQa41z"
                "U"
                "VfM6EYvP"
            |]
            [| "Patient Age weeks"; "sMjDbv2mUe"; "fN"; "gA7rZjQaI"; "3"; "4YVfN7EY"; "" |]
            [| "Patient Age month"; "oV"; "pIgA82ZjR"; "c"; "dw4oWQN7"; ""; "1kScK3B" |]
            [|
                "Patient Age months"
                "yRpJhA8s0"
                "V"
                "IFdx5oWg"
                ""
                "9t1lTcK"
                "WuOmgdx5pW"
            |]
            [| "Patient Age year"; "t"; "uOmGAx5p"; ""; "iCau1lT"; "5DXvOmGe85"; "6qYiP9" |]
            [|
                "Patient Age years"
                "DXvPmGey"
                ""
                "rLjDau2"
                "eM6EXvPnGe"
                "fz71Yi"
                "2AUOLjDbu"
            |]
         |],
         French,
         (61, 11, 0, 2),
         "61 rLjDau2, 11 IFdx5oWg, 2 a")
        ([|
            [| "Patient Age day"; "4oVf"; "RpIgA82"; "ScJ"; "Fdw4oW"; "G0"; "t1kSc" |]
            [| "Patient Age days"; "0URpJhA"; "1VS"; "OIFdx5"; "P8"; "C9t1l"; "D" |]
            [| "Patient Age week"; "at1"; "XuOmGd"; "Yh"; "LiCau"; "M"; "96qY" |]
            [| "Patient Age weeks"; "GDXvPm"; "tq"; "TrLjD"; "U"; "Hfz7"; "" |]
            [| "Patient Age month"; "fz"; "2AUsL"; "3"; "QoIg"; ""; "Ecw" |]
            [| "Patient Age months"; "bJ3BU"; "c"; "ZxRL"; ""; "NlF"; "O8GZxRpJgA" |]
            [| "Patient Age year"; "l"; "8G0x"; ""; "WuO"; "XhP8G0"; "Ki" |]
            [|
                "Patient Age years"
                "hPJG0ySpJ"
                "iCwt1"
                "5DxuOmGd"
                "6qXh"
                "TrKiCau"
                "UeL"
            |]
         |],
         Spanish,
         (27, 0, 0, 5),
         "27 TrKiCau, 5 C9t1l")
        ([|
            [|
                "Patient Age day"
                ""
                "J2AUsLj"
                "w3nVfM6EYS"
                "TQoIgz"
                "URbJ3AUsM"
                "HEcw4"
            |]
            [|
                "Patient Age days"
                "RbJ3BUs"
                "Ecw4YVfN7E"
                "FZxRLI"
                "s0kSMJ3BV"
                "tNlFc"
                "gO8GZxRp"
            |]
            [|
                "Patient Age week"
                "NlFdw4oWQN"
                "O8G0xR"
                "B9t1kScK3"
                "CWuOl"
                "pXhP8G0y"
                "qKiC"
            |]
            [|
                "Patient Age weeks"
                "XhPJG0"
                "KiCwt1lTc"
                "L5DWu"
                "y6qXhP9H"
                "zTrK"
                "mUeL5DX"
            |]
            [|
                "Patient Age month"
                "TrLiCau1l"
                "U"
                "Hfz6qYiP"
                "I2ATrLjCa"
                "v"
                "wQKHfz7q"
            |]
            [| "Patient Age months"; "3nheM6EXvP"; "Qo"; "RbI2AUOLj"; "E"; "FZwQoICz"; "" |]
            [| "Patient Age year"; "Zx"; "0kRbJ3AUs"; "N"; "OIFZxRoI"; ""; "CwtNlFc" |]
            [|
                "Patient Age years"
                "9s0kScJ3B"
                "W"
                "XgO8GAxR"
                ""
                "L4CWuNl"
                "y5pXhO8G0U"
            |]
         |],
         Dutch,
         (92, 7, 0, 6),
         "92 W, 7 Qo, 6 Ecw4YVfN7E")
        ([|
            [| "Patient Age day"; ""; "mUe"; "nHfz6qYiP9"; "aI"; "bv3XUeM6D"; "Y" |]
            [| "Patient Age days"; "v3n"; "wQoHfz71Yi"; "jR"; "kEcv3nVPM"; "7"; "8s0j" |]
            [| "Patient Age week"; "FZxQoI"; "s0kRbJ3"; "tNH"; "gOIFZx"; "hB"; "4CVtN" |]
            [| "Patient Age weeks"; "B9s0kSM"; "CWt"; "pXgO8G"; "qK"; "dL4CW"; "e" |]
            [| "Patient Age month"; "L5C"; "yspXhP"; "zt"; "mgdL5"; "n"; "aH1z" |]
            [| "Patient Age months"; "Hey6qk"; "I1"; "v2mUe"; "w"; "jQaI"; "" |]
            [| "Patient Age year"; "da"; "ebv3n"; "E"; "rZjR"; ""; "fN7" |]
            [| "Patient Age years"; "MkEcv"; "N"; "A8s0"; ""; "oWg"; "pJhB8s0kRb" |]
         |],
         German,
         (12, 8, 0, 4),
         "12 years, 8 w, 4 kEcv3nVPM")
        ([|
            [| "Patient Age day"; "d"; "eyspXhP8"; ""; "2mTdL5D"; "PnGey60XhP"; "QaH1zT" |]
            [|
                "Patient Age days"
                "nHey6qkh"
                ""
                "bv2mUeL"
                "YwPnHfy6qY"
                "ZjQaI2"
                "MGDbv3mUe"
            |]
            [|
                "Patient Age week"
                ""
                "kDbv3nU"
                "7EYwQKHfz7"
                "8rZjRL"
                "VsMkEyv3n"
                "WfN7F"
            |]
            [|
                "Patient Age weeks"
                "tMkEcv3"
                "gN7FZwQoIC"
                "hA8s0j"
                "EBVtNkEcw"
                "roWgO"
                "spJhB8s0"
            |]
            [|
                "Patient Age month"
                "oWgO8FZxRo"
                "pJhBvs"
                "cK4CwtNlF"
                "dx5pj"
                "0ySqJhB9"
                "1lTd"
            |]
            [|
                "Patient Age months"
                "ySqKhB"
                "lTdL4CWuo"
                "mGey5"
                "9H1zSqKi"
                "au2m"
                "XvPnGey"
            |]
            [|
                "Patient Age year"
                "u2mgdL5DW"
                "vPnhe"
                "iQa41zTr"
                "jDbu"
                "6EYvPnH"
                "7rZ"
            |]
            [| "Patient Age years"; "EYwPn"; "rZjQaI2z"; ""; "fN7EYwQ"; "gA8rZjRa"; "" |]
         |],
         Dutch,
         (78, 3, 0, 0),
         "78 rZjQaI2z, 3 lTdL4CWuo")
        ([|
            [| "Patient Age day"; "5"; "SpJh"; ""; "Gdx"; "H0ySqJhB93"; "u1" |]
            [| "Patient Age days"; "1ySq"; ""; "pmG"; "c9H1zSqKiB"; "Ca"; "DXvPJGey6" |]
            [| "Patient Age week"; ""; "XvP"; "YiQaH1zTrK"; "Lj"; "M6EYvPnHB"; "z" |]
            [|
                "Patient Age weeks"
                "6EY"
                "7rZjQaI2zT"
                "Us"
                "VfN7EYwQn"
                "I"
                "J3BvsMkE"
            |]
            [| "Patient Age month"; "gA8rZjRbI2"; "3B"; "4oWfN7Fzw"; "R"; "ScK3BVtn"; "" |]
            [| "Patient Age months"; "cK"; "dx5"; "0yspJh"; "1l"; "Omgdx"; "P" |]
            [| "Patient Age year"; "mGd"; "9H0ySq"; "au"; "XvOmG"; "Y"; "LjCa" |]
            [| "Patient Age years"; "iQ9H1z"; "jd"; "60XvP"; "7"; "UrLj"; "" |]
         |],
         German,
         (43, 4, 1, 1),
         "43 7, 4 1l, 1 Lj, 1 Gdx")
        ([|
            [| "Patient Age day"; "IgA8rZjR"; "J3BV"; "w4oWfN7"; "xRp"; "kScK3B"; "lF" |]
            [| "Patient Age days"; "ScK4"; "FdxroWg"; "G0y"; "t1lfcK"; "uO"; "hP9G0" |]
            [|
                "Patient Age week"
                "OmGdx5p"
                "P9H"
                "Cau1lT"
                "DXvOmGex5"
                "qYiP9"
                "rLjCau"
            |]
            [|
                "Patient Age weeks"
                "Yic9H1zS"
                ""
                "M60XvPn"
                "z7qYiQaH1z"
                "AUrLjD"
                "nVeM6EyvP"
            |]
            [|
                "Patient Age month"
                ""
                "VfM6EYv"
                "Igz7rZiQaI"
                "J3AUsM"
                "w4nVfN6EY"
                "xroIg"
            |]
            [|
                "Patient Age months"
                "4YVfN7E"
                "RLIgA8rZjR"
                "SbJ3BV"
                "Fcw4oifN7"
                "GZxRp"
                "t0kSc63B"
            |]
            [|
                "Patient Age year"
                "0xRpJgA8s0"
                "1kScK3"
                "OlFdx4oWg"
                "P8G0y"
                "c9t1lScK"
                "ZWuO"
            |]

            [|
                "Patient Age years"
                "9t1lTc"
                "WuOmgdx5p"
                "XhP93"
                "KiCa41lT"
                "L5DX"
                "y6qYhP9"
            |]
         |],
         English,
         (8, 11, 1, 1),
         "8 9t1lTc, 11 4YVfN7E, 1 OmGdx5p, 1 IgA8rZjR")
        ([|
            [| "Patient Age day"; "AUsL"; ""; "oIg"; "bJ3A"; ""; "Zxr" |]
            [| "Patient Age days"; "w4YVf"; "x"; "kSbJ"; ""; "8GZ"; "9t0kScJ3BV" |]
            [| "Patient Age week"; "G"; "t1kS"; ""; "hb8"; "ic9t1lScK4"; "5Z" |]
            [| "Patient Age weeks"; "C9t1"; ""; "qXh"; "rKiCa41lTd"; "eL"; "fy6qYhP9H" |]

            [| "Patient Age month"; ""; "96q"; "WTrLjCau2l"; "XU"; "nHfz7qYiQ"; "a" |]
            [|
                "Patient Age months"
                "Hfz"
                "I2AUOLjDbu"
                "v3"
                "wQoIfz7rl"
                "j"
                "kEcw3nVf"
            |]
            [| "Patient Age year"; "RbJ3AUsMjD"; "Ec"; "FZxRoIgA7"; "s"; "tNlfcw4o"; "" |]
            [| "Patient Age years"; "Nl"; "O8GZxRpJg"; "B"; "CWuNlFd7"; ""; "qKi" |]
         |],
         French,
         (73, 7, 0, 4),
         "73 B, 7 v3, 4 kSbJ")
        ([|
            [|
                "Patient Age day"
                "e85DXvOmG"
                "f96qY"
                "2WTrLjCa"
                "3mUe"
                "QnHfztq"
                "RaI"
            |]
            [|
                "Patient Age days"
                "oHfz7"
                "bI2AUrLj"
                "cv3n"
                "ZwQoIfz"
                "0jR"
                "nkEcw3"
            |]
            [| "Patient Age week"; "URbJ3AUs"; "HEcw"; "7FZxRoI"; "8s0"; "VtNlfc"; "Wg" |]
            [| "Patient Age weeks"; "tNlF"; "gO8GZxR"; "hB9"; "4CWuNl"; "5p"; "SqKiB" |]
            [| "Patient Age month"; "pXhP8G0"; "qKi"; "dL5ZWu"; "ey"; "1zTNK"; "2" |]
            [| "Patient Age months"; "zTr"; "mUeL5D"; "nH"; "aI2zT"; "bv3mUeM5"; "YwQn" |]
            [|
                "Patient Age year"
                ""
                "wQKHfz7"
                "jRLI2AUrLj"
                "kEbv3n"
                "7FYwQoIfz"
                "8sZjR"
            |]
            [|
                "Patient Age years"
                "FZwQoIC"
                "s0jRbJ2AUs"
                "tNkEcw"
                "gO7FZxQoI"
                "hB8s0"
                "4YVtNlEc"
            |]
         |],
         English,
         (94, 7, 0, 3),
         "94 FZwQoIC, 7 zTr, 3 oHfz7")
        ([|
            [|
                "Patient Age day"
                "5pXhP8G0y"
                "S"
                "TdL5ZWuO"
                ""
                "H1zTqKi"
                "u2mUdL5Dxu"
            |]
            [| "Patient Age days"; "1"; "2mUeL5DX"; ""; "QaI2zTr"; "Dbv3mUeM5D"; "EYwQnH" |]
            [|
                "Patient Age week"
                "bv3XUeM6"
                ""
                "ZjRaI2A"
                "MkEbv3nVeM"
                "N7FYwQ"
                "A8sZjRb52"
            |]
            [| "Patient Age weeks"; ""; "8s0"; "VtNkEcw3nV"; ""; "Jhb"; "K4YVtNlEcw" |]
            [| "Patient Age month"; "h"; "4CVt"; ""; "SqJ"; "TdK4CWQNlF"; "Ge" |]
            [| "Patient Age months"; "dL4C"; ""; "1zS"; "2WTdL5CWuO"; "PJ"; "QKH1zTqKi" |]
            [| "Patient Age year"; ""; "aH1"; "bu2mUOL5DX"; "Yv"; "ZiQaI1zTr"; "M" |]
            [|
                "Patient Age years"
                "jQa"
                "kDbv3mUeMG"
                "HE"
                "urZjRaI2A"
                "v"
                "VfN7FYwQ"
            |]
         |],
         French,
         (59, 8, 1, 4),
         "59 HE, 8 1zS, 1 ZjRaI2A, 4 days")
        ([|
            [| "Patient Age day"; "JhB8s"; "K"; "x5pW"; ""; "lTd"; "mGex5p" |]
            [|
                "Patient Age days"
                "TdL4CWuN"
                "Gey5pXhO8"
                "H1VSq"
                "u2WTdL5C"
                "vPJG"
                "iQ9H1zT"
            |]
            [|
                "Patient Age week"
                "PnGey60Xh"
                "QaH1z"
                "Dbu2mUOL"
                "EYvP"
                "rZiQaI1"
                "sMj"
            |]
            [|
                "Patient Age weeks"
                "ZjQaI"
                "MGDbv3mU"
                "NHEY"
                "AurZjRa"
                "BUs"
                "oVfN71"
            |]
            [| "Patient Age month"; "VsMkEyv3"; "WfN7"; "JgA8sZj"; "K3B"; "x4oWgN"; "yR" |]
            [| "Patient Age months"; "roWg"; "spJhB8s"; "ScK"; "Fdx5ZW"; "G0"; "t1lTN" |]
            [| "Patient Age year"; "0ySqJhB"; "1lT"; "OmGex5"; "P9"; "Cau2l"; "D" |]
            [| "Patient Age years"; "au2"; "XvPnGe"; "Yi"; "LjDxu"; "M"; "z7rY" |]
         |],
         English,
         (25, 3, 0, 6),
         "25 au2, 3 roWg, 6 TdL4CWuN")
        ([|
            [| "Patient Age day"; "BVsMkEyv3n"; "oW"; "pJgA8sZjR"; "c"; "dx4oWgN7"; "" |]
            [| "Patient Age days"; "xr"; "yRpJhB8s0"; "l"; "mFdx5ZWg"; ""; "at1lTcK" |]
            [|
                "Patient Age week"
                "H0ySqJhB9"
                "u"
                "vOmGex5p"
                ""
                "FCau2lT"
                "GDXvPmGey5"
            |]
            [|
                "Patient Age weeks"
                "C"
                "DXvPJGey"
                ""
                "rLjDxu2"
                "eM6EXvPnHe"
                "fz7rYi"
            |]
            [|
                "Patient Age month"
                "M6EYvPnH"
                ""
                "AUsMjDb"
                "nVfN6EYwPn"
                "oIgA7r"
                "bJ3BUsMkD"
            |]
            [|
                "Patient Age months"
                ""
                "J3BvsMk"
                "w4oifN7FYw"
                "xRpIgA"
                "kScJ3BVPM"
                "lFdw4"
            |]
            [|
                "Patient Age year"
                "ScK3BVt"
                "Fdx4oWgN7F"
                "G0"
                "t1lScK4BV"
                "uOmFdx5oWg"
                "hP"
            |]
            [| "Patient Age years"; "Omgd"; ""; "Cat"; "DXuOmGAx5p"; "qY"; "rLiCauolT" |]
         |],
         Dutch,
         (90, 4, 2, 1),
         "90 years, 4 J3BvsMk, 2 DXvPJGey, 1 oW")
        ([|
            [| "Patient Age day"; "fM6EYv"; "Cz"; "DAUsM"; "q"; "QoIg"; "" |]
            [| "Patient Age days"; "oI"; "bJ3Bv"; "c"; "ZxRp"; ""; "NlF" |]
            [| "Patient Age week"; "kScK3"; "l"; "8G0y"; ""; "WuO"; "XhPJG0ySpJ" |]
            [| "Patient Age weeks"; "u"; "hP9G"; ""; "5DX"; "6qYhP9HByS"; "Tr" |]
            [| "Patient Age month"; "qYiP"; "rLjCa"; "eMGDXvPm"; "fztq"; "2AurLjD"; "3nU" |]
            [|
                "Patient Age months"
                "AUrLj"
                "nVeM6Eyv"
                "oIfz"
                "bJ2AUsL"
                "cw3"
                "ZxQoIg"
            |]
            [| "Patient Age year"; "w4nVfN6E"; "xroI"; "kebJ3BU"; "lfc"; "8FZxRp"; "9s" |]
            [| "Patient Age years"; "GZxR"; "t0kSc63"; "uNl"; "hO8G0x"; "iB"; "5CWuO" |]
         |],
         Italian,
         (10, 11, 0, 5),
         "10 5CWuO, 11 ZxQoIg, 5 NlF")
        ([|
            [|
                "Patient Age day"
                "6qYiP9"
                "TrLFCau2l"
                "UeMGD"
                "HfztqYiQ"
                "I2AT"
                "v3nUeM6"
            |]
            [|
                "Patient Age days"
                "2AUrLjDxu"
                "3nVeM"
                "QoIfz7rY"
                ""
                "Ecw3nVf"
                "FZxQoIgz"
            |]
            [| "Patient Age week"; "cwqnVfN6EY"; "Zx"; "0kebJ3BUs"; "N"; "O8FZxRLI"; "" |]
            [| "Patient Age weeks"; "8G"; "9t0kScJ3B"; "W"; "XhO8G0xR"; ""; "LFCWuOl" |]
            [|
                "Patient Age month"
                "ic9t1lScK"
                "5"
                "6pXhP9G0"
                ""
                "UdL5Dxu"
                "Hey6qkhP9H"
            |]
            [|
                "Patient Age months"
                "e"
                "fy6qYhP9"
                ""
                "3mUeM5D"
                "qnHfz6qYiP"
                "daI2AT"
            |]
            [|
                "Patient Age year"
                "nHfz7qYi"
                ""
                "bv3nheM"
                "YwQoifz7rY"
                "ZjRbI2"
                "MkEcv3nVf"
            |]
            [|
                "Patient Age years"
                ""
                "kEcw3nV"
                "7FZxQoIgz7"
                "8s0kRb"
                "VtNlEcw4n"
                "WgO8F"
            |]
         |],
         Dutch,
         (76, 0, 1, 2),
         "76 kEcw3nV, 1 Zx, 2 3nVeM")
        ([|
            [| "Patient Age day"; "Kic9t1l"; "L5C"; "y6pXhP"; "zT"; "mUdL5"; "n" |]
            [| "Patient Age days"; "UeL"; "Hfy6qY"; "I2"; "vpmUe"; "w"; "jdaI" |]
            [| "Patient Age week"; "QnHfz7"; "Ra"; "Ebv3n"; "F"; "sZjR"; "" |]
            [| "Patient Age weeks"; "0j"; "nkEcw"; "a"; "b8s0"; ""; "oWg" |]
            [| "Patient Age month"; "VtNlf"; "W"; "JhB9"; ""; "x5p"; "ySqKhB9tnk" |]
            [| "Patient Age months"; "5"; "SqKi"; ""; "Gey"; "H1ztqKiC9t"; "u2" |]
            [| "Patient Age year"; "1zTN"; ""; "PnH"; "QaI1zTrliC"; "Db"; "EYwPn" |]
            [| "Patient Age years"; "bv3mUeM"; "YwQ"; "ZjRa"; "Mkebv3n"; "N71"; "A82ZjR" |]
         |],
         Italian,
         (41, 7, 1, 2),
         "41 A82ZjR, 7 u2, 1 week, 2 jdaI")
        ([|
            [|
                "Patient Age day"
                "CVtNlfc"
                "pWgO8FZxRp"
                "qJhB9s"
                "dK4CWtNlF"
                "ex5pX"
                "BySqKhB9"
            |]
            [|
                "Patient Age days"
                "85pXhO8G0x"
                "VSqKiB"
                "lTdL5CWuO"
                "mGeys"
                "9H1ztqKi"
                "au2m"
            |]
            [|
                "Patient Age week"
                "H1zTqK"
                "u2mUdL5Dx"
                "vPnHe"
                "iQaI1zTr"
                "jDbv"
                "6EYwPnH"
            |]
            [|
                "Patient Age weeks"
                "Dbv3mUeM5"
                "EYwQn"
                "rZjdaI2A"
                "sMke"
                "fN71YwQ"
                "gA8"
            |]
            [|
                "Patient Age month"
                "N7FYw"
                "A8sZjRb5"
                "BVtM"
                "oWgN7FZ"
                "pJhA8s0jRb"
                "cK4BVt"
            |]
            [| "Patient Age months"; "Jh"; "K4YVtNlEc"; "x"; "ySpJhB9s"; ""; "mGdx5pj" |]
            [|
                "Patient Age year"
                "TdK4CWQNl"
                "G"
                "H1ySqKhB"
                ""
                "vPmGey5"
                "ic9H1zSqKi"
            |]
            [|
                "Patient Age years"
                "P"
                "QKH1zTqK"
                ""
                "EXvPnhe"
                "rYiQa41zTr"
                "sLjDb5"
            |]
         |],
         English,
         (6, 8, 2, 3),
         "6 P, 8 Jh, 2 Dbv3mUeM5, 3 85pXhO8G0x")
        ([|
            [| "Patient Age day"; "fN7"; "gA8sZjRb52"; "3B"; "4oWgN7FZw"; "R"; "ScK4BVtN" |]
            [| "Patient Age days"; "pJhb8s0kRb"; "cK"; "dx5oWgO8F"; "0"; "1lTcK4Cw"; "" |]
            [| "Patient Age week"; "lT"; "mGex5"; "9"; "au"; "XvpmG"; "Y" |]
            [| "Patient Age weeks"; "vPJ"; "iQ9H1z"; "jD"; "6EXvP"; "7"; "UsLj" |]
            [| "Patient Age month"; "rZiQaI"; "sM"; "fN6EY"; "g"; "3XUs"; "" |]
            [| "Patient Age months"; "BU"; "oVfN7"; "p"; "cJ3B"; ""; "0xR" |]
            [| "Patient Age year"; "x4oWg"; "y"; "VScK"; ""; "JG0"; "9t1lTcK4CV" |]
            [| "Patient Age years"; "G"; "t1lT"; ""; "hP9"; "iCau1lTd74"; "5D" |]
         |],
         Spanish,
         (27, 3, 0, 3),
         "27 iCau1lTd74, 3 months, 3 1lTcK4Cw")
        ([|
            [|
                "Patient Age day"
                "7rZiQaI1zT"
                ""
                "Vf96EYw"
                "Iga7rZjQaI"
                "J3XUsM"
                "w4nVfN7EY"
            |]
            [|
                "Patient Age days"
                ""
                "4oVfN71"
                "RpIgA82ZjR"
                "ScJ3BV"
                "Fdw4oWfN7"
                "G0xRp"
            |]
            [|
                "Patient Age week"
                "dx4oWgN"
                "0URpJhA8s0"
                "1VScK4"
                "OIFdx5oWg"
                "P8G0y"
                "C9t1lfcK"
            |]
            [|
                "Patient Age weeks"
                "9G0ySMJhB9"
                "at1lTN"
                "XuOmGdx5p"
                "YhP9H"
                "LiCau1lT"
                "M5DX"
            |]
            [|
                "Patient Age month"
                "FCau2l"
                "GDXvPmGey"
                "6qYiQ"
                "TrLjdau2"
                "UeM6"
                "Hfz71Yi"
            |]
            [|
                "Patient Age months"
                "eM6EXvPnH"
                "fz7rY"
                "2AUsLjDb"
                "3nVf"
                "QoIgz7r"
                "RbJ"
            |]
            [|
                "Patient Age year"
                "oIgA7"
                "bJ3BUsMk"
                "cw4Y"
                "ZxRLIgA"
                "0kS"
                "NlFcw4"
            |]
            [|
                "Patient Age years"
                "kScJ3BVP"
                "lFdw"
                "8G0xRpJ"
                "9t1kScK3BV"
                "WuOlFd"
                "XhP8G0yRp"
            |]
         |],
         English,
         (92, 4, 1, 5),
         "92 kScJ3BVP, 4 eM6EXvPnH, 1 dx4oWgN, 5 days")
        ([|
            [| "Patient Age day"; "LFCa"; ""; "z6q"; "ATrLjdau2m"; "nU"; "oHfz7qYiQ" |]
            [| "Patient Age days"; ""; "Ifz"; "J2AUsLjDb5"; "63"; "TQoIgz7rZ"; "U" |]
            [|
                "Patient Age week"
                "QoI"
                "RbJ3XUsMkD"
                "Ec"
                "FZxRLIgA8"
                "s"
                "tNlFcw4o"
            |]
            [| "Patient Age weeks"; "0kScJ3BVPM"; "Nl"; "O8G0xRpJg"; "B"; "CWuOlFdx"; "" |]
            [| "Patient Age month"; "Wu"; "XhPJG0ySp"; "K"; "L5DWuOmG"; ""; "zTrKiCa" |]
            [| "Patient Age months"; "6qYhP9HBy"; "T"; "UeM5"; ""; "I"; "v3XU" |]
            [| "Patient Age year"; "2AurLj"; "3n"; "QoHfz"; "R"; "Ecv3"; "" |]
            [| "Patient Age years"; "cw"; "ZxQoI"; "0"; "NHEc"; ""; "Bvs" |]
         |],
         Spanish,
         (57, 11, 1, 5),
         "57 years, 11 I, 1 s, 5 TQoIgz7rZ")
        ([|
            [| "Patient Age day"; "CWuO"; "pXhPJG0"; "qKi"; "dL5DWu"; "ey"; "1zTrK" |]
            [| "Patient Age days"; "y6qYhP9"; "zTr"; "mUeM5D"; "nH"; "aI2WT"; "b" |]
            [| "Patient Age week"; "I2A"; "v3nUeM"; "wQ"; "jRbI2"; "k"; "7FZw" |]
            [|
                "Patient Age weeks"
                "Ecw3nV"
                "FZxQoIg"
                "s0URbJ3AUs"
                "tNHEcw"
                "gOIFZxRoI"
                "hB8s0"
            |]
            [|
                "Patient Age month"
                "O8FZxRL"
                "B9s0kSMJ3B"
                "CWtNlF"
                "pXgO8GZxR"
                "qKhB9"
                "dL4CWuNl"
            |]
            [|
                "Patient Age months"
                "KiB9t1kScK"
                "LFCWuO"
                "yspXhP8G0"
                "ztqKi"
                "mTdL5DWu"
                "nGey"
            |]
            [|
                "Patient Age year"
                "UdL5Dx"
                "Hey6qkhP9"
                "I1zTr"
                "v2mUeL5D"
                "wPnH"
                "jQaI2zT"
            |]
            [|
                "Patient Age years"
                "qnHfz6qYi"
                "daI2A"
                "ebv3nUeM"
                "EYwQ"
                "rZjRLI2"
                "sMk"
            |]
         |],
         Dutch,
         (23, 0, 2, 1),
         "23 daI2A, 2 FZxQoIg, 1 pXhPJG0")
        ([|
            [|
                "Patient Age day"
                ""
                "hB9s0kS"
                "4CWtNlFcw4"
                "5p"
                "SqKhB9t0k"
                "TdL4CWuNlF"
            |]
            [| "Patient Age days"; "q"; "dLFC"; ""; "1zS"; "2mTdL5ZWuO"; "Pn" |]
            [| "Patient Age week"; "mUdL"; ""; "aI1"; "bv2mUeL5DX"; "Yw"; "ZTQaI2zTr" |]
            [| "Patient Age weeks"; ""; "jda"; "kDbv3nUeM6"; "7E"; "8rZjRLI2A"; "V" |]
            [|
                "Patient Age month"
                "sZj"
                "tMkEcv3nVP"
                "gN"
                "hA8s0jRbJ"
                "E"
                "roWgO7FZ"
            |]
            [| "Patient Age months"; "BVtNlEcw4n"; "oW"; "pJhBvs0kS"; "c"; "dx5pWgO8"; "" |]
            [| "Patient Age year"; "x5"; "ySqKhB9tn"; "l"; "mGey5pXh"; ""; "au2mTdL" |]
            [|
                "Patient Age years"
                "H1ztqKiC9"
                "u"
                "vPnhey6q"
                ""
                "jDbu2mU"
                "6EYvPnHBy6"
            |]
         |],
         German,
         (87, 8, 2, 2),
         "87 years, 8 c, 2 7E, 2 1zS")
        ([|
            [| "Patient Age day"; "8sZjR"; "VtMkEcv3"; "WgN7"; "JDA8s0j"; "KEB"; "xroWgO" |]
            [| "Patient Age days"; "4BVtNlEc"; "5oWg"; "SpJhBvs"; "TcK"; "Gdx5pW"; "H0" |]
            [| "Patient Age week"; "ex5p"; "BySqKhB"; "olT"; "pmGey5"; "P9"; "Cau2W" |]
            [| "Patient Age weeks"; "9H1ztqK"; "au2"; "XvPnGe"; "Yi"; "LjDbu"; "M" |]
            [| "Patient Age month"; "jDb"; "6EYwPn"; "7r"; "UsMkD"; "V"; "IgAu" |]
            [| "Patient Age months"; "fN71Yw"; "gA"; "3BVsM"; "4"; "RpJg"; "ScK3BVt" |]
            [|
                "Patient Age year"
                "pJhA8s0jR"
                "cK4BV"
                "dx5oWg"
                "0yspJhB8s"
                "1lfcK"
                "Omgdx5pW"
            |]
            [|
                "Patient Age years"
                "lTcK4CWtNl"
                "mGdx5p"
                "9H0ySqkhB"
                "au1lT"
                "XvOmGex5"
                "YiP9"
            |]
         |],
         Italian,
         (8, 8, 2, 0),
         "8 YiP9, 8 ScK3BVt, 2 M")
        ([|
            [| "Patient Age day"; "m"; "96EYwPnH"; ""; "AUsMGDb"; "nVfNHEYwQn"; "oIgAur" |]
            [|
                "Patient Age days"
                "VfN7EYwQ"
                ""
                "J3BVsMk"
                "w4oWfN7Fzw"
                "xRpJgA"
                "kScK3BVtM"
            |]
            [|
                "Patient Age week"
                ""
                "ScK4BVt"
                "FdxroWgO7F"
                "G0yspJ"
                "t1lfcK4CV"
                "uOmFd"
            |]
            [|
                "Patient Age weeks"
                "1lTcK4C"
                "OmGdx5pjgO"
                "P9H0yS"
                "Cau1lTdK4"
                "D"
                "qYiP9H1y"
            |]
            [| "Patient Age month"; "Xvpm"; ""; "Ljd"; "M6DXvPnGey"; "z7"; "AUrLjDxu2" |]
            [| "Patient Age months"; ""; "UsL"; "VfM6EYvPnH"; "Ig"; "J3AUsMjDb"; "w" |]
            [|
                "Patient Age year"
                "3XU"
                "4YVfN7EYwQ"
                "Ro"
                "SbJ3BvsMk"
                "F"
                "GZxRpjgA"
            |]
            [| "Patient Age years"; "dw4oWfN7FZ"; "0x"; "1kScK3BVt"; "O"; "b8G0yRpJ"; "" |]
         |],
         German,
         (74, 3, 1, 3),
         "74 O, 3 Ig, 1 G0yspJ, 3 w4oWfN7Fzw")
        ([|
            [| "Patient Age day"; "D"; "qYic"; ""; "eM6"; "fz7qYiQKH1"; "2A" |]
            [| "Patient Age days"; "z7rY"; "AUsLjDb"; "nVf"; "oIgz"; "bJDAUsM"; "cwq" |]
            [|
                "Patient Age week"
                "J3XUs"
                "w4nVfN7E"
                "xRoI"
                "kSbJ3Bv"
                "lFc"
                "8GZxRp"
            |]
            [| "Patient Age weeks"; "Fdw4oWfN"; "G0xR"; "t1kScK3"; "uol"; "hb8G0y"; "ic" |]
            [| "Patient Age month"; "P8G0"; "C9t1lfc"; "DWu"; "qXhP93"; "rK"; "eL5DX" |]
            [| "Patient Age months"; "LiCau1l"; "M5D"; "96qYiP"; "WT"; "XUeM6"; "n" |]
            [| "Patient Age year"; "UeM"; "Hfz71Y"; "I2"; "v3nVe"; "w"; "jRbJ" |]
            [| "Patient Age years"; "QoIgz7"; "Rb"; "Ecw4n"; "F"; "s0ke"; "" |]
         |],
         Italian,
         (39, 4, 2, 4),
         "39 years, 4 n, 2 ic, 4 cwq")
        ([|
            [| "Patient Age day"; "hP"; "iC9t1lfcK"; "5"; "6qXhP9G0"; ""; "UeL5DXu" |]
            [|
                "Patient Age days"
                "rLiCau1lT"
                "e"
                "f96qYiP9"
                ""
                "3mUeM6D"
                "QnHfztqYiQ"
            |]
            [| "Patient Age week"; "n"; "oHfz71Yi"; ""; "cv3nVeM"; "ZwQoIfz7rl"; "0jRbJ2" |]
            [|
                "Patient Age weeks"
                "TQoIgz7r"
                ""
                "kEcw4nV"
                "7FZxroIgA7"
                "8s0keb"
                "VtNlfcw4o"
            |]
            [|
                "Patient Age month"
                ""
                "tNlFcw4"
                "gO8GZxRpjg"
                "hB9t0k"
                "4CWuNlFdw"
                "5pXhO"
            |]
            [|
                "Patient Age months"
                "CWuOlFd"
                "pXhP8G0yRp"
                "qKic9t"
                "dL5ZWuOmF"
                "ey60X"
                "1zTqKiCa"
            |]
            [|
                "Patient Age year"
                "y6qXhP930y"
                "zTrKiC"
                "mUeL5DXRO"
                "n"
                "aI2zTrLi"
                ""
            |]
            [| "Patient Age years"; ""; "v3X"; "wQKHfz7qYi"; "jR"; "kEbv3nVeM"; "7" |]
         |],
         French,
         (4, 11, 2, 4),
         "4 wQKHfz7qYi, 11 qKic9t, 2 kEcw4nV, 4 f96qYiP9")
        ([|
            [| "Patient Age day"; "9s"; "WtNlF"; "X"; "khB9"; ""; "85p" |]
            [| "Patient Age days"; "4CWuO"; "5"; "SqKi"; ""; "Gey"; "H1zTqKiCwt" |]
            [| "Patient Age week"; "e"; "1zTr"; ""; "PnH"; "QaI2zTrLiC"; "Db" |]
            [| "Patient Age weeks"; "aI2W"; ""; "YwQ"; "ZjRaI2AUrL"; "Mk"; "N7FYwQoif" |]
            [| "Patient Age month"; ""; "7FZ"; "8s0jRb"; "Vt"; "WgO"; "Jhb8s0" |]
            [| "Patient Age months"; "gOIFZxRo"; "hB8s"; "4CVtNlF"; "5pW"; "SqJhB9"; "Td" |]
            [| "Patient Age year"; "qKhB"; "dL4CWuN"; "ey5"; "1VSqKi"; "2W"; "PJGey" |]
            [| "Patient Age years"; "mTdL5DW"; "nGe"; "aH1zTN"; "bu"; "YvPnH"; "Z" |]
         |],
         Spanish,
         (25, 0, 1, 5),
         "25 YvPnH, 1 QaI2zTrLiC, 5 Gey")
        ([|
            [|
                "Patient Age day"
                "MkEcv3nVe"
                "N7FZw"
                "A8s0jRbJ"
                "BVtN"
                "oWga7FZ"
                "pJh"
            |]
            [|
                "Patient Age days"
                "WgO7F"
                "JhB8s0kS"
                "K4CV"
                "x5pWgO8"
                "ySq"
                "lTdK4C"
            |]
            [|
                "Patient Age week"
                "SqKhB9t0"
                "TdL4CWuNl"
                "G"
                "H1VSqKiB"
                ""
                "vPmGey6"
            |]
            [|
                "Patient Age weeks"
                "2mTdL5ZWu"
                "P"
                "QaH1zTNK"
                ""
                "EYvPnHe"
                "rZiQaI1zTr"
            |]
            [|
                "Patient Age month"
                "Y"
                "ZTQaI2zT"
                ""
                "NHEYwQn"
                "A7rZjRaI2A"
                "BUsMke"
            |]
            [|
                "Patient Age months"
                "8rZjRLI2"
                ""
                "WfN7FYw"
                "JgA8sZjRb5"
                "K3BVtM"
                "x4oWgN7FZ"
            |]
            [|
                "Patient Age year"
                ""
                "roWgO7F"
                "spJhB8s0kR"
                "ScK4CV"
                "Fdx5ZWgO8"
                "G0ySM"
            |]
            [|
                "Patient Age years"
                "dx5pjgO"
                "0ySqJhB9t0"
                "1lTdK4"
                "OmGex5pXR"
                "P9H1y"
                "Cau2lTdL"
            |]
         |],
         French,
         (90, 7, 1, 6),
         "90 1lTdK4, 7 WfN7FYw, 1 G, 6 K4CV")
        ([|
            [| "Patient Age day"; "EYS"; "rZTQaI"; "sM"; "fN6EY"; "g"; "3BUs" |]
            [| "Patient Age days"; "A8rZjR"; "BV"; "oWfN7"; "p"; "cK3B"; "" |]
            [| "Patient Age week"; "KE"; "xroWg"; "y"; "lScK"; ""; "9G0" |]
            [| "Patient Age weeks"; "Gdx5p"; "H"; "u1lT"; ""; "SP9"; "FCau2lTdL4" |]
            [| "Patient Age month"; "P"; "Cau2"; ""; "qYi"; "rLjDau2mUd"; "eM" |]
            [| "Patient Age months"; "LjDb"; ""; "z7r"; "AUsMjDbv2m"; "nV"; "oIgA7rZjQ" |]
            [| "Patient Age year"; ""; "IgA"; "J3BvsMkEbv"; "w4"; "xRpIgA82Z"; "k" |]
            [| "Patient Age years"; "RpJ"; "ScK3BV"; "Fd"; "G0yRp"; "t1lScK"; "uO" |]
         |],
         Spanish,
         (55, 8, 3, 0),
         "55 t1lScK, 8 nV, 3 SP9")
        ([|
            [|
                "Patient Age day"
                "iP9H1zSqKi"
                "jCau2W"
                "6DXvPJGey"
                "7qYiQ"
                "UrLjDau2"
                "VeM6"
            |]
            [|
                "Patient Age days"
                "sLjDbu"
                "PM6EYvPnH"
                "Cz7rZ"
                "DAUsMjDb"
                "3nVf"
                "QoIga7r"
            |]
            [|
                "Patient Age week"
                "nVfNHEYwQ"
                "oIgAu"
                "bJ3BUsMk"
                "cw4o"
                "ZxRpIgA"
                "0kS"
            |]
            [|
                "Patient Age weeks"
                "xRpJg"
                "kScK3BVt"
                "lFdx"
                "8G0yRpJ"
                "9t1"
                "WuOIFd"
            |]
            [|
                "Patient Age month"
                "t1lfcK4C"
                "uOmF"
                "hP9G0yS"
                "iCa"
                "5DXuOm"
                "6qYhP9H0y"
            |]
            [|
                "Patient Age months"
                ""
                "qYiP9H1"
                "rLjCau2l"
                ""
                "fztqYiQ"
                "2AurLjDau2"
            |]
            [| "Patient Age year"; "z"; "AUrLjDxu"; ""; "oIfz7rl"; "bJ2AUsLjDb"; "cw3nVf" |]
            [|
                "Patient Age years"
                "J3AUsMjD"
                ""
                "xroIgA7"
                "kebJ3BUsMk"
                "lEcw4o"
                "8FZxRpIgA"
            |]
         |],
         Dutch,
         (21, 3, 2, 2),
         "21 years, 3 qYiP9H1, 2 kScK3BVt, 2 PM6EYvPnH")
        ([|
            [| "Patient Age day"; "9t1lScK4CV"; "Wu"; "XhP9G0ySM"; "K"; "L5DXuOmG"; "" |]
            [| "Patient Age days"; "5D"; "6qYiP9H1y"; "T"; "UeMGDXvP"; ""; "I2ATrLj" |]
            [| "Patient Age week"; "fz7qYiQKH"; "2"; "3nVeM6Ey"; ""; "RbJ"; "Ecw3nVfM6E" |]
            [| "Patient Age weeks"; "bJDAUs"; "cw"; "ZxroI"; "0"; "NlEc"; "" |]
            [| "Patient Age month"; "lF"; "8GZxR"; "9"; "WuNl"; ""; "KEB" |]
            [| "Patient Age months"; "hb8G0"; "i"; "5CWu"; ""; "TqK"; "UdL5DxuOmG" |]
            [| "Patient Age year"; "r"; "eL5D"; ""; "2zT"; "pmUeM5DXvO"; "qn" |]
            [| "Patient Age years"; "XUeM"; ""; "aI2"; "bv3nheM6EX"; "Yw"; "ZjRbI2AUs" |]
         |],
         German,
         (41, 4, 2, 1),
         "41 bv3nheM6EX, 4 months, 2 0, 1 K")
        ([|
            [|
                "Patient Age day"
                "NlFcw4"
                "O8GZxRpIg"
                "B9t0k"
                "CWuNlF"
                "pXRO8G0xR"
                "qKEB9"
            |]
            [|
                "Patient Age days"
                "Xhb8G0y"
                "KiB9t1lScK"
                "L5CWuO"
                "y6pXhPJG0"
                "zTqKi"
                "mUdL5DWu"
            |]
            [|
                "Patient Age week"
                "TrKiCat1lT"
                "UeL5DX"
                "Hfy6qYhP9"
                "ICzTr"
                "vpmUeM5D"
                "wqnH"
            |]
            [|
                "Patient Age weeks"
                "3mUeM6"
                "QnHfztqYi"
                "RaI2A"
                "Ebv3nheM"
                "FYwQ"
                "sZjRbI2"
            |]
            [|
                "Patient Age month"
                "ZwQoIfz7r"
                "0jRbJ"
                "nkEcw3nV"
                "a7FZ"
                "b8s0kRb"
                "BVt"
            |]
            [|
                "Patient Age months"
                "8s0ke"
                "VtNlfcw4"
                "WgO8"
                "JhB9s0k"
                "K4C"
                "x5pXgO"
            |]
            [| "Patient Age year"; "4CWuNlFd"; "5pXh"; "SqKiB9t"; "TdL"; "GeyspX"; "H1" |]
            [| "Patient Age years"; "ey60"; "1zTqKiC"; "2mU"; "PnHey6"; "Qa"; "Dbv2m" |]
         |],
         Dutch,
         (6, 11, 2, 1),
         "6 1zTqKiC, 11 VtNlfcw4, 2 QnHfztqYi, 1 O8GZxRpIg")
        ([|
            [| "Patient Age day"; ""; "smj"; "tnkEcw3nVf"; "ga"; "hA8s0kRbJ"; "4" |]
            [|
                "Patient Age days"
                "B8s"
                "CVtNlfcw4o"
                "pW"
                "qJhB9s0kS"
                "d"
                "ex5pXgO8"
            |]
            [| "Patient Age week"; "74CWuNlFdw"; "85"; "ySqKiB9t1"; "l"; "mGeyspXh"; "" |]
            [| "Patient Age weeks"; "Ge"; "H1zTqKiCw"; "u"; "vPnHey6q"; ""; "jDbv2mU" |]
            [|
                "Patient Age month"
                "QaI2zTrLi"
                "D"
                "EYwqnHfz"
                ""
                "sMkebv3"
                "fN7EYwQoHf"
            |]
            [| "Patient Age months"; "M"; "N7FYwQoi"; ""; "BVt"; "oWgN7FZwQo"; "pJ" |]
            [| "Patient Age year"; "Wg"; "Jhb8s"; "K"; "x5ZW"; ""; "lTc" |]
            [| "Patient Age years"; "SqJhB"; "T"; "Gex5"; ""; "u2l"; "vPmGey5pXh" |]
         |],
         German,
         (72, 0, 2, 5),
         "72 years, 2 vPnHey6q, 5 qJhB9s0kS")
        ([|
            [| "Patient Age day"; "iQaI2zT"; "jDb"; "6EYwqn"; "7r"; "UsMkD"; "V" |]
            [| "Patient Age days"; "sMk"; "fN7FYw"; "gA"; "3BVtM"; "4"; "RpJh" |]
            [| "Patient Age week"; "oWga7F"; "pJ"; "cK4YV"; "d"; "0ySp"; "" |]
            [|
                "Patient Age weeks"
                "yS"
                "lTdK4"
                "mGex5pXg"
                "9H1y"
                "au2lT"
                "XvpmGey5"
            |]

            [|
                "Patient Age month"
                "u2WTdL5CWu"
                "vPmGey"
                "iQ9H1zTqK"
                "jDau2"
                "6EXvPnhe"
                "7rYi"
            |]
            [|
                "Patient Age months"
                "EYvPnH"
                "rZiQaI1zT"
                "sMjDb"
                "f96EYwPn"
                "ga7r"
                "3XUsMkD"
            |]
            [|
                "Patient Age year"
                "A7rZjRaI2"
                "BUsMk"
                "oVfN71Yw"
                "pIgA"
                "cJ3BVsM"
                "dw4"
            |]
            [|
                "Patient Age years"
                "K3BVt"
                "x4oWgN7F"
                "URpJ"
                "VScK4BV"
                "IFd"
                "8G0ySp"
            |]
         |],
         English,
         (37, 7, 2, 5),
         "37 K3BVt, 7 EYvPnH, 2 yS, 5 sMk")
        ([|
            [|
                "Patient Age day"
                "au2lTdL"
                "XvPmGey6pX"
                "YiQ9H1"
                "LjDau2mgd"
                "M6EXv"
                "z7rYiQaH"
            |]
            [|
                "Patient Age days"
                "6EYvPnHey6"
                ""
                "Usm"
                "Vf96EYwPnH"
                "Ig"
                "J3AUsMkDb"
            |]
            [| "Patient Age week"; ""; "3BU"; "4oVfN71YwQ"; "Rp"; "ScJ3BVsMk"; "F" |]
            [|
                "Patient Age weeks"
                "cK3"
                "d74oWgN7FZ"
                "0U"
                "1VScK4BVt"
                "O"
                "P8G0yspJ"
            |]
            [| "Patient Age month"; "mFdx5ZWgO8"; "9G"; "at1lTcK4C"; "X"; "YhP9H0yS"; "" |]
            [| "Patient Age months"; "SP"; "FCau2lTdL"; "G"; "6qYiQ9H1"; ""; "UeM60Xv" |]
            [|
                "Patient Age year"
                "rLjDxu2mU"
                "e"
                "fz7rYiQa"
                ""
                "3nVfM6E"
                "QoIgz7rZiQ"
            |]
            [|
                "Patient Age years"
                "n"
                "oIgA7rZj"
                ""
                "cw4YVfN"
                "ZxRLIgA8rZ"
                "0kSbJ3"
            |]
         |],
         French,
         (2, 3, 2, 0),
         "2 years, 3 G, 2 0U")
        ([|
            [| "Patient Age day"; "OmFdx5ZW"; "P9G0"; "Cat1lTc"; "DXu"; "qYhP9H"; "rl" |]
            [| "Patient Age days"; "YSP9"; "LFCau2l"; "M5D"; "z6qYic"; "AT"; "nUeM6" |]
            [| "Patient Age week"; "UrLjDau"; "VeM"; "Ifz7rY"; "J2"; "63nVf"; "T" |]
            [| "Patient Age weeks"; "3nV"; "QoIga7"; "Rb"; "Ecw4Y"; "F"; "s0kS" |]
            [| "Patient Age month"; "ZxRpIg"; "0k"; "NlFdw"; "O"; "B9t1"; "" |]
            [| "Patient Age months"; "9t"; "WuOIF"; "X"; "KiC9"; ""; "y6q" |]
            [|
                "Patient Age year"
                "5DXuO"
                "6qYhP9H0"
                "TrLi"
                "UeM5DXv"
                "Hfz6qYiP"
                "I2WT"
            |]
            [|
                "Patient Age years"
                "fztqYi"
                "2AurLjDau"
                "3nUeM"
                "QoHfz71Y"
                "RbI2"
                "Ecv3nVP"
            |]
         |],
         English,
         (23, 3, 1, 6),
         "23 fztqYi, 3 9t, 1 UrLjDau, 6 YSP9")
        ([|
            [|
                "Patient Age day"
                "GZxRpIgA"
                ""
                "QNlFdw4"
                "RO8G0xRpJg"
                "hB9t1k"
                "4CWuolFdx"
            |]
            [|
                "Patient Age days"
                ""
                "CWuOIFd"
                "pXhP8G0ySp"
                "qKiC9t"
                "dL5DWuOmg"
                "ey6qX"
            |]
            [|
                "Patient Age week"
                "L5DXuOm"
                "y6qYhP9H0y"
                "zTrLiC"
                "mUeM5DXvO"
                "nHf96"
                "aI2WTrLj"
            |]
            [|
                "Patient Age weeks"
                "HfztqYiQ9H"
                "I2ATrL"
                "v3nUeM60X"
                "wQoHf"
                "jRbI2AUO"
                ""
            |]
            [|
                "Patient Age month"
                "Rb"
                "Ecw3nVfM6"
                "FZxQoIgz7r"
                "s0"
                "tNHEcw4nV"
                "g"
            |]
            [|
                "Patient Age months"
                "NlE"
                "O8FZxRLIgA"
                "B9"
                "CWtNlFzw4"
                "p"
                "qKhB9t0k"
            |]
            [| "Patient Age year"; "XhO8G0xRpJ"; "KE"; "LFCWuOlFd"; "y"; "zSqKiC9t"; "" |]
            [| "Patient Age years"; "Tq"; "UdL5DxuOm"; "H"; "I1zTrKiC"; ""; "wPnHfy6" |]
         |],
         French,
         (88, 4, 3, 1),
         "88 H, 4 B9, 3 v3nUeM60X, 1 QNlFdw4")
        ([|
            [| "Patient Age day"; "jRbJ"; ""; "7FZ"; "8s0URbJ3AU"; "Vt"; "WgO7FZxRo" |]
            [| "Patient Age days"; ""; "gO8"; "hB9s0kSMJ3"; "4C"; "5pXgO"; "S" |]
            [| "Patient Age week"; "pXRO8G0x"; "qKEB"; "dLFCWuO"; "ey5"; "1zSqKi"; "2m" |]
            [| "Patient Age weeks"; "zTqK"; "mUdL5DW"; "nHe"; "aI1zTr"; "bv"; "YSPnH" |]
            [| "Patient Age month"; "vpmUeM5"; "wqn"; "jQaI2A"; "kD"; "7EYwQ"; "8" |]
            [| "Patient Age months"; "FYw"; "sZjRbI"; "tM"; "gN7FZ"; "D"; "EBVt" |]
            [| "Patient Age year"; "b8s0kR"; "BV"; "oWgOI"; "p"; "cK4C"; "" |]
            [| "Patient Age years"; "K4"; "x5pXg"; "y"; "lTdL"; ""; "9H1" |]
         |],
         English,
         (53, 11, 3, 1),
         "53 K4, 11 FYw, 3 zTqK, 1 jRbJ")
        ([|
            [|
                "Patient Age day"
                "bvpmUeM5D"
                "Y"
                "ZjQaI2WT"
                ""
                "N7EYwQK"
                "A8rZjRaI2A"
            |]
            [| "Patient Age days"; "7"; "8sZjRbI2"; ""; "WQN7FZw"; "JDA8s0jRbJ"; "KEBVtN" |]
            [|
                "Patient Age week"
                "hA8s0kRb"
                ""
                "5oWgOIF"
                "SpJhBvs0kS"
                "TcK4CV"
                "Gdx5pWgO8"
            |]
            [|
                "Patient Age weeks"
                ""
                "ex5pXgO"
                "BySqKhB9t0"
                "olTdL4"
                "pmGey5pXh"
                "P9H1z"
            |]
            [|
                "Patient Age month"
                "mGeyspX"
                "9H1ztqKiC9"
                "au2mgd"
                "XvPnGey6q"
                "YiQaH"
                "LjDbu2mU"
            |]
            [|
                "Patient Age months"
                "iQaI1zTrKi"
                "jDbv2m"
                "6EYwPnHfy"
                "7rZjQ"
                "UsMGDbv3"
                "VfNH"
            |]
            [|
                "Patient Age year"
                "sMkebv"
                "fN7EYwQoH"
                "gA8rZ"
                "3BVsMkEy"
                "4oWf"
                "RpJgA8s"
            |]
            [| "Patient Age years"; "oWgN7FZwQ"; "p"; "cK"; "dxroWgO7F"; "0"; "1lfcK4CV" |]
         |],
         Dutch,
         (19, 0, 3, 4),
         "19 p, 3 ex5pXgO, 4 8sZjRbI2")
        ([|
            [| "Patient Age day"; "PmGey"; "Q"; "Dau2"; ""; "rYi"; "sLjDbu2mUO" |]
            [| "Patient Age days"; "l"; "mjDb"; ""; "z7r"; "AUsMGDbv3m"; "nV" |]
            [| "Patient Age week"; "UsMk"; ""; "IgA"; "J3BVsMkEyv"; "w4"; "xRpJgA8sZ" |]
            [| "Patient Age weeks"; ""; "RpJ"; "ScKEBVtNkE"; "Fd"; "G0yspJhB8"; "t" |]
            [| "Patient Age month"; "0yS"; "1lTcK4CwtN"; "Om"; "P9H0y"; "C"; "DXvO" |]
            [| "Patient Age months"; "au2l"; "XvpmGey"; "Yic"; "Ljdau2"; "M6"; "z7qYi" |]
            [| "Patient Age year"; "6EXvPnh"; "7rY"; "UsLjDb"; "Vf"; "Igz7r"; "J" |]
            [| "Patient Age years"; "ga7"; "3XUsMk"; "4n"; "RoIgA"; "S"; "Fcw4" |]
         |],
         Italian,
         (39, 7, 2, 2),
         "39 Fcw4, 7 z7qYi, 2 t, 2 nV")
        ([|
            [| "Patient Age day"; "G0ySp"; "t1lTcK4C"; "uOmG"; "hP9H0yS"; "iCa"; "5DXvOm" |]
            [| "Patient Age days"; "CauolTdL"; "DXvp"; "qYic9H1"; "rLj"; "eM6DXv"; "fz" |]
            [|
                "Patient Age week"
                "M6EX"
                "z7rYiQa"
                "AUsLjDbu2m"
                "nVfM6E"
                "oIgz7rZ"
                "bJDAUsMjDb"
            |]
            [|
                "Patient Age weeks"
                "I"
                "J3AUsMkD"
                ""
                "xRoIgAu"
                "kSbJ3BvsMk"
                "lFcw4o"
            |]
            [|
                "Patient Age month"
                "ScJ3BVsM"
                ""
                "G0xRpJg"
                "tnkScK3BVt"
                "uolFdx"
                "hb8G0yRpJ"
            |]
            [|
                "Patient Age months"
                ""
                "P8G0ysp"
                "C9t1lfcK4C"
                "DWuOmg"
                "qXhP9G0yS"
                "rKiCa"
            |]
            [|
                "Patient Age year"
                "YhP9H0y"
                "LiCau1lTd7"
                "85DXvO"
                "96qYiP9H1"
                "WTrLj"
                "mUeM6DXv"
            |]
            [|
                "Patient Age years"
                "TrLjdau2mT"
                "UeM60X"
                "Hfz71YiQa"
                "I2AUr"
                "v3nVeM6E"
                "wQoI"
            |]
         |],
         Dutch,
         (4, 8, 3, 3),
         "4 UeM60X, 8 P8G0ysp, 3 J3AUsMkD, 3 DXvp")
        ([|
            [| "Patient Age day"; "k"; "lF"; "8GAxR"; "9"; "Wuol"; "" |]
            [| "Patient Age days"; "uO"; "hP8G0"; "i"; "5DWu"; ""; "TrK" |]
            [| "Patient Age week"; "qYhP9"; "r"; "e85D"; ""; "2zT"; "3mUeMGDXvP" |]
            [| "Patient Age weeks"; "A"; "nUeM"; ""; "bI2"; "cv3nVeM6Ey"; "Zw" |]
            [| "Patient Age month"; "63nV"; ""; "URb"; "kEcw4nVfN6"; "7F"; "8s0kebJ3B" |]
            [| "Patient Age months"; ""; "s0k"; "tNlFcw4oif"; "gO"; "hB9t0kSc6"; "4" |]
            [|
                "Patient Age year"
                "B9t"
                "CWuOlFdx4o"
                "pX"
                "qKic9t1lS"
                "d"
                "ey6pXhP9"
            |]
            [| "Patient Age years"; "L5DWuOmgdx"; "y6"; "zTrKiCa41"; "m"; "nHfy"; "" |]
         |],
         Italian,
         (70, 3, 2, 6),
         "70 years, 3 4, 2 Zw, 6 TrK")
        ([|
            [|
                "Patient Age day"
                "c63nVf"
                "ZTQoIgz7r"
                "0jRbJ"
                "NkEcwqnV"
                "O7FZ"
                "B8s0keb"
            |]
            [|
                "Patient Age days"
                "8FZxRoIgA"
                "9s0kS"
                "WtNlFcw4"
                "XgO8"
                "khB9t0k"
                "74C"
            |]
            [|
                "Patient Age week"
                "hB9t1"
                "4CWuolFd"
                "5pXh"
                "SqKic9t"
                "TdL"
                "Gey6pX"
            |]
            [| "Patient Age weeks"; "dL5DWuOm"; "ey6q"; "1zTrKiC"; "2mU"; "PnHfy6"; "Qa" |]
            [| "Patient Age month"; "nHf9"; "aI2WTrL"; "bv3"; "YwQnHf"; "Zj"; "MkEbv" |]
            [|
                "Patient Age months"
                "jRbI2AU"
                "kEcv3nVeM6"
                "7FZwQo"
                "8s0jRbJ2A"
                "VtNkEcw3nV"
                "Wga7FZ"
            |]
            [|
                "Patient Age year"
                "tNHEcw4n"
                ""
                "hB8s0kS"
                "4CVtNlfcw4"
                "5pWgO8"
                "SqJhB930k"
            |]
            [|
                "Patient Age years"
                ""
                "qKhB9t0"
                "dL4CWuNlFd"
                "ey5pXh"
                "1VSqKiB9t"
                "2WTdL"
            |]
         |],
         English,
         (35, 4, 4, 0),
         "35 years, 4 jRbI2AU, 4 dL5DWuOm")
        ([|
            [| "Patient Age day"; "Pn"; "QaI2WTrLj"; "D"; "EYwQnHfz"; ""; "sMkEbv3" |]
            [|
                "Patient Age days"
                "ZjRbI2AUr"
                "M"
                "N7FZwQoI"
                ""
                "BVtnkEc"
                "oWga7FZxQo"
            |]
            [| "Patient Age week"; "V"; "WgO7FZxR"; ""; "K4CVtNl"; "x5pWgO82Zx"; "yS" |]
            [| "Patient Age weeks"; "5pXg"; ""; "T"; "Ge85"; ""; "u2W" |]
            [| "Patient Age month"; "1zSqK"; "2"; "PnGe"; ""; "Dbu"; "EYvPnHey6q" |]
            [| "Patient Age months"; "b"; "YSPn"; ""; "MGD"; "N6EYwQnHfz"; "A7" |]
            [| "Patient Age year"; "7EYw"; ""; "VsM"; "WfN7FYwQoi"; "Jg"; "K3BVtMkEc" |]
            [| "Patient Age years"; ""; "EBV"; "roWgO7FZxQ"; "Rp"; "ScK4YVtNl"; "F" |]
         |],
         Spanish,
         (55, 11, 2, 5),
         "55 ScK4YVtNl, 11 N6EYwQnHfz, 2 weeks, 5 BVtnkEc")
        ([|
            [| "Patient Age day"; "H1"; "u2mTd"; "v"; "iQaH"; "jDbu2mU"; "6EY" |]
            [|
                "Patient Age days"
                "Db52mUeL5D"
                "EYSPnH"
                "rZTQaI2zT"
                "sMjDb"
                "fN6EYwQn"
                "gA7r"
            |]
            [|
                "Patient Age week"
                "N7EYwQ"
                "A8rZjRaI2"
                "BVsMk"
                "oWfN7FYw"
                "pJgA"
                "c63BVtM"
            |]
            [|
                "Patient Age weeks"
                "JDA8s0jRb"
                "KEBVt"
                "x4oWgO7F"
                "yRpJ"
                "lScK4YV"
                "mFd"
            |]
            [|
                "Patient Age month"
                "TcK4C"
                "Gdx5pWgO"
                "H0yS"
                "u1lTdK4"
                "ROm"
                "SP9H1y"
            |]
            [| "Patient Age months"; "pmGey5pX"; "P9H1"; "Cau2WTd"; "DXv"; "qYiQKH"; "rL" |]
            [| "Patient Age year"; "YiQa"; "LjDbu2m"; "M6E"; "z7rZiQ"; "AU"; "nVfN6" |]
            [| "Patient Age years"; "UsMGDbv"; "VfN"; "IgAurZ"; "J3"; "w4oVf"; "x" |]
         |],
         English,
         (21, 0, 3, 1),
         "21 UsMGDbv, 3 JDA8s0jRb, 1 H1")
        ([|
            [| "Patient Age day"; "lTc"; "mGdx5pWgO8"; "9H"; "a41lTdK4C"; "X"; "YSP9H1yS" |]
            [| "Patient Age days"; "vOmGey5pXh"; "iP"; "jCau2WTdL"; "6"; "7qYiQ9H1"; "" |]
            [| "Patient Age week"; "rY"; "sLjDbu2mU"; "P"; "Cz7rZiQa"; ""; "3nVfN6E" |]
            [|
                "Patient Age weeks"
                "AUsMGDbv3"
                "n"
                "oIgAurZj"
                ""
                "cw4oVfN"
                "ZxRpIgA82Z"
            |]
            [|
                "Patient Age month"
                "w"
                "xRpJgA8s"
                ""
                "lFdx4oW"
                "8G0URpJhA8"
                "9t1VSc"
            |]
            [|
                "Patient Age months"
                "G0yspJhB"
                ""
                "uOmFdx5"
                "hP9G0ySMJh"
                "iCat1l"
                "5DXuOmGdx"
            |]
            [| "Patient Age year"; ""; "DXv"; "qYiP"; ""; "eMG"; "fztqYiQ9H1" |]
            [| "Patient Age years"; "M"; "z7qY"; ""; "nVe"; "oIfz7rYiQa"; "bJ" |]
         |],
         Spanish,
         (86, 7, 3, 2),
         "86 oIfz7rYiQa, 7 iCat1l, 3 cw4oVfN, 2 7qYiQ9H1")
        ([|
            [| "Patient Age day"; "zw4"; "AxRpJg"; "0k"; "NlFd7"; "O"; "B9t1" |]
            [| "Patient Age days"; "8G0yRp"; "9t"; "WuOmF"; "X"; "KiCa"; "" |]
            [| "Patient Age week"; "iC"; "5DXvO"; "6"; "TrLF"; ""; "Hfz" |]
            [| "Patient Age weeks"; "eM6DX"; "f"; "2AUr"; "3nVeM6E"; "QoI"; "RbJ2AU" |]
            [|
                "Patient Age month"
                "oIgz7r"
                "bJDAUsMjD"
                "cwqnV"
                "ZxroIgA7"
                "0kRb"
                "NlEcw4Y"
            |]
            [|
                "Patient Age months"
                "kSbJ3BvsM"
                "lFcw4"
                "8GZxRpIg"
                "9t0k"
                "WuNlFdw"
                "XhO"
            |]
            [|
                "Patient Age year"
                "uolFd"
                "hb8G0yRp"
                "iB9t"
                "5CWuOmF"
                "6pX"
                "TqKiCw"
            |]
            [| "Patient Age years"; "qXhP9G0y"; "rKiC"; "eL5DXuO"; "fy6"; "CzTrLi"; "pm" |]
         |],
         English,
         (51, 9, 0, 1),
         "51 qXhP9G0y, 9 kSbJ3BvsM, 1 zw4")
        ([|
            [|
                "Patient Age day"
                "QoICz7rZiQ"
                "RbJDAU"
                "EcwqnVfN6"
                "FZxQo"
                "s0kRbJ3X"
                "tNlE"
            |]
            [|
                "Patient Age days"
                "0kSbJ3"
                "NlFcw4oVf"
                "O"
                "B9t0kScJ"
                "CWuNlFdw4"
                "p"
            |]
            [|
                "Patient Age week"
                "Wuo"
                "XhO8G0yRpJ"
                "Ki"
                "L5CWuOIFd"
                "y"
                "zTqKiCwt"
            |]
            [| "Patient Age weeks"; "6qXhP9G0yS"; "Tr"; "UeL5DXuOm"; "H"; "ICzTrLiC"; "" |]
            [| "Patient Age month"; "2z"; "3mUeMGDXv"; "Q"; "RaI2AurL"; ""; "FYwQoHf" |]
            [|
                "Patient Age months"
                "cv3nVeM6E"
                "Z"
                "mjRbJ2AU"
                ""
                "a7FZxQo"
                "A8s0kRbJ3A"
            |]
            [| "Patient Age year"; "7"; "8s0kebJ3"; ""; "WgO8FZx"; "JhB9s0kSMJ"; "K4CWtN" |]
            [|
                "Patient Age years"
                "hB9t0kSc"
                ""
                "5pXhO8G"
                "SqKiB9t1kS"
                "TdL5CW"
                "GeyspXhP8"
            |]
         |],
         German,
         (17, 3, 3, 5),
         "17 SqKiB9t1kS, 3 months, 3 H, 5 B9t0kScJ")
        ([|
            [| "Patient Age day"; "I2zT"; "v3mUeMG"; "wQn"; "jRaI2A"; "kE"; "7FYwQ" |]
            [| "Patient Age days"; "Ecv3nVe"; "Fzw"; "smjRbJ"; "tn"; "gN7FZ"; "h" |]
            [| "Patient Age week"; "O7F"; "B8s0ke"; "CV"; "pWgO8"; "q"; "dK4C" |]
            [| "Patient Age weeks"; "khB9t0"; "74"; "85pXh"; "y"; "lTdL"; "" |]
            [| "Patient Age month"; "Td"; "Gey6p"; "H"; "u2mU"; ""; "iQa" |]
            [| "Patient Age months"; "PnHfy"; "Q"; "Dbvp"; ""; "rZj"; "sMkDbv3nUe" |]
            [| "Patient Age year"; "Z"; "MkEb"; ""; "A8s"; "BVtMkE"; "oW" |]
            [|
                "Patient Age years"
                "VtNkEcw3n"
                "Wga7F"
                "Jhb8s0kR"
                "K4YV"
                "x5oWgO8"
                "ySp"
            |]
         |],
         Italian,
         (37, 4, 3, 4),
         "37 ySp, 4 sMkDbv3nUe, 3 weeks, 4 h")
        ([|
            [|
                "Patient Age day"
                ""
                "nGey6pX"
                "aH1zTqKiCw"
                "bu2mUd"
                "yvPnHey6q"
                "liQaI"
            |]
            [|
                "Patient Age days"
                "vPnHfy6"
                "iQaICzTrLi"
                "jDbvpm"
                "6EYwqnHfz"
                "7rZjQ"
                "UsMkDbv3"
            |]
            [|
                "Patient Age week"
                "rZjRaI2Aur"
                "sMkEbv"
                "fN7FYwQoH"
                "gA8sZ"
                "3BVtMkEc"
                "4oWg"
            |]
            [|
                "Patient Age weeks"
                "BVtnkE"
                "oWga7FZxQ"
                "pJhb8"
                "cK4BVtNl"
                "dx5o"
                "0ySpJhB"
            |]
            [| "Patient Age month"; "x5pWgO82Z"; "y"; "lTdK4CWt"; ""; "9"; "auolTdL4" |]
            [| "Patient Age months"; "H1VSqKiB9t"; "u2"; "vPmGey6pX"; "i"; "jDau2mgd"; "" |]
            [| "Patient Age year"; "Db"; "EYvPnHey6"; "r"; "sMjDbv2m"; ""; "ga7rZjQ" |]
            [|
                "Patient Age years"
                "N6EYwQnHf"
                "A"
                "BUsMkebv"
                ""
                "pIgA82Z"
                "cJ3BVsMkEc"
            |]
         |],
         German,
         (2, 11, 3, 4),
         "2 years, 11 i, 3 cK4BVtNl, 4 6EYwqnHfz")
        ([|
            [| "Patient Age day"; ""; "0yS"; "1lTdK4CWtN"; "Om"; "P9HBySqKh"; "C" |]
            [| "Patient Age days"; "9H1"; "au2lTdL5CW"; "Xv"; "YiQ9H1ztq"; "L"; "M6EX" |]
            [| "Patient Age week"; "jDbu2m"; "6E"; "7rZ"; "UsmjDb"; "Vf"; "Iga7r" |]
            [| "Patient Age weeks"; "fN6EYwQ"; "gA7"; "3BUsMk"; "4o"; "RpIgA"; "S" |]
            [| "Patient Age month"; "pJg"; "c63BVt"; "d7"; "0URpJ"; "1"; "OlFd" |]
            [| "Patient Age months"; "lScK4Y"; "mF"; "9G0yS"; "a"; "XuOm"; "" |]
            [| "Patient Age year"; "RO"; "SP9H1"; "F"; "5DXv"; ""; "TrL" |]
            [| "Patient Age years"; "qYiQK"; "r"; "eM6E"; ""; "2AU"; "3nVfM6EYvP" |]
         |],
         Italian,
         (68, 0, 4, 1),
         "68 3nVfM6EYvP, 4 S, 1 C")
        ([|
            [| "Patient Age day"; "R"; "Sc63BVtM"; ""; "G0xRpJh"; "t1kScK4BVt"; "uOlFdx" |]
            [|
                "Patient Age days"
                "1lScK4YV"
                ""
                "P9G0ySp"
                "Cat1lTcK4C"
                "DXuOmG"
                "qkhP9H0yS"
            |]
            [|
                "Patient Age week"
                ""
                "YSP9H1y"
                "LiCau2lTdL"
                "M5DXvp"
                "z6qYic9H1"
                "ATrLj"
            |]
            [|
                "Patient Age weeks"
                "7qYiQ9H"
                "UrLjDau2mg"
                "VeM6EX"
                "Ifz7rYiQa"
                "52AUs"
                "63nVfM6E"
            |]
            [|
                "Patient Age month"
                "DAUsMjDbv2"
                "3nVfN6"
                "QoIga7rZj"
                "RbJ3X"
                "Ecw4YVfN"
                "FZxR"
            |]
            [|
                "Patient Age months"
                "cw4oVf"
                "ZxRpIgA82"
                "0kScJ"
                "NlFdw4oW"
                "O8G0"
                "B9t1kSc"
            |]
            [|
                "Patient Age year"
                "8G0URpJhA"
                "9t1VS"
                "WuOIFdx5"
                "XhP8"
                "KiC9t1l"
                "L5D"
            |]
            [| "Patient Age years"; "iCat1"; "5DXuOmGd"; ""; "TrLiCau"; "UeM5DXvO"; "" |]
         |],
         French,
         (33, 7, 4, 1),
         "33 years, 7 0kScJ, 4 VeM6EX, 1 day")
        ([|
            [| "Patient Age day"; "J"; "w3nV"; ""; "kRb"; "lEcw4nVfN7"; "8F" |]
            [| "Patient Age days"; "Fcw4"; ""; "30k"; "QNlFdw4oWf"; "RO"; "hB9t1kScK" |]
            [| "Patient Age week"; ""; "B9t"; "CWuOIFdx5o"; "pX"; "qKiC9t1lf"; "d" |]
            [|
                "Patient Age weeks"
                "KiC"
                "L5DXuOmGdx"
                "y6"
                "zTrLiCau1"
                "m"
                "nHf96qYi"
            |]
            [| "Patient Age month"; "UeMGDXvPmG"; "Hf"; "I2ATrLjda"; "v"; "wQoHfz71"; "" |]
            [| "Patient Age months"; "Qo"; "RbJ2A"; "Ecw3nV"; "FZ"; "s0URb"; "t" |]
            [| "Patient Age year"; "0kR"; "NlEcw4"; "O8"; "B9s0k"; "C"; "pXgO" |]
            [| "Patient Age years"; "WuNlFd"; "Xh"; "KEB9t"; "L"; "yspX"; "" |]
         |],
         Spanish,
         (53, 8, 4, 0),
         "53 yspX, 8 s0URb, 4 m")
        ([|
            [| "Patient Age day"; "mUeM5DXv"; "nHfz"; "aI2ATrL"; "bv3"; "YwQoHf"; "Zj" |]
            [| "Patient Age days"; "wQoI"; "jRbJ2AU"; "kEc"; "7FZTQo"; "8s"; "VtNkE" |]
            [|
                "Patient Age week"
                "s0kRbJ3"
                "tNl"
                "gO8FZx"
                "hB9s0kSbJ"
                "4CWtN"
                "5pXgO8GZ"
            |]
            [|
                "Patient Age weeks"
                "CWuNlFdw"
                ""
                "qKEB9t1"
                "dLFCWuOlFd"
                "ey5pXh"
                "1zSqKic9t"
            |]
            [|
                "Patient Age month"
                ""
                "zTqKiCw"
                "mUdL5DWuOm"
                "nHey6q"
                "aI1zTrKiC"
                "bv2mU"
            |]
            [|
                "Patient Age months"
                "ICzTrLi"
                "vpmUeM5DXv"
                "wPnHfz"
                "jQaI2ATrL"
                "kDbv3"
                "7EYwQKHf"
            |]
            [|
                "Patient Age year"
                "Ebv3nUeM6E"
                "FYwQoH"
                "sZjRbI2AU"
                "tMkEc"
                "QN7FZwQo"
                "DA8s"
            |]
            [|
                "Patient Age years"
                "a7FZxQ"
                "A8s0kRbJ3"
                "BVtNH"
                "oWgOIFZx"
                "pJhB"
                "cK4CVtN"
            |]
         |],
         French,
         (19, 3, 3, 2),
         "19 BVtNH, 3 wPnHfz, 3 qKEB9t1, 2 kEc")
        ([|
            [| "Patient Age day"; "ey6pXhPJ"; ""; "2mU"; "PnHey6qXhP"; ""; "Db5" |]
            [| "Patient Age days"; "aICzT"; "b"; "YwPn"; ""; "MkD"; "N7EYwQKHfz" |]
            [| "Patient Age week"; "k"; "7FYw"; ""; "VPM"; "WQN7FZwQoI"; "JD" |]
            [| "Patient Age weeks"; "gN7F"; ""; "4BV"; "5oWgOIFZxR"; "Sp"; "TcK4CVtNl" |]
            [| "Patient Age month"; ""; "dK4"; "Ax5pXgO8GZ"; "By"; "olTdL4CWu"; "O" |]
            [|
                "Patient Age months"
                "lTd"
                "mGeyspXhP8"
                "9H"
                "au2mTdL5D"
                "X"
                "YiQaH1zT"
            |]
            [| "Patient Age year"; "vPnHey6qkh"; "iQ"; "jDbv2mUeL"; "6"; "7rZjQaI2"; "" |]
            [| "Patient Age years"; "rZ"; "sMkebv3nU"; "f"; "gA8rZjRL"; ""; "4oWfN7F" |]
         |],
         Spanish,
         (84, 5, 0, 2),
         "84 years, 5 X, 2 MkD")
        ([|
            [|
                "Patient Age day"
                "SqJhB9s0k"
                "TNK4C"
                "GAx5pXgO"
                "HByS"
                "u1lTdL4"
                "vOm"
            |]
            [|
                "Patient Age days"
                "2lTdL"
                "PmGeyspX"
                "Q9H1"
                "Dau2mTd"
                "EXv"
                "rYiQaH"
            |]
            [| "Patient Age week"; "yvPnHey6"; "liQa"; "mjDbv2m"; "M6E"; "z7rZTQ"; "AU" |]
            [| "Patient Age weeks"; "7rZj"; "UsMkDbv"; "VfN"; "IgA8rZ"; "J3"; "w4oWf" |]
            [| "Patient Age month"; "3BVtMkE"; "4oW"; "RpJDA8"; "Sc"; "Fdxro"; "G" |]
            [| "Patient Age months"; "dx5"; "0ySpJh"; "1l"; "OmGdx"; "P9H0ySqJ"; "Cau1" |]
            [|
                "Patient Age year"
                ""
                "auolTdL"
                "XvpmGey5pX"
                "Yic9H1"
                "LjCau2mTd"
                "M6DXv"
            |]
            [|
                "Patient Age years"
                "jDau2mg"
                "6EXvPnhey6"
                "7rYiQa"
                "UsLjDbu2m"
                "VfM6E"
                "Igz7rZiQ"
            |]
         |],
         Dutch,
         (49, 11, 4, 4),
         "49 6EXvPnhey6, 11 0ySpJh, 4 UsMkDbv, 4 PmGeyspX")
        ([|
            [|
                "Patient Age day"
                "J3BVtMkEc"
                "w"
                "xRpJDA8s"
                ""
                "lFdx4oW"
                "8G0yRpJhB8"
            |]
            [| "Patient Age days"; "F"; "G0ySpJhB"; ""; "uOmGdx5"; "hP9H0ySqJh"; "iCau1l" |]
            [|
                "Patient Age week"
                "P9HBySqK"
                ""
                "DXvpmGe"
                "qYiP9H1zSq"
                "rLjCau"
                "eM6DXvPJG"
            |]
            [| "Patient Age weeks"; ""; "M6E"; "z7rYiQaH1z"; "AU"; "nVf"; "oICz7rZiQa" |]
            [| "Patient Age month"; "V"; "Iga7"; ""; "w4n"; "xRoIgAurZj"; "kS" |]
            [| "Patient Age months"; "RpIg"; ""; "Fdw"; "G0xRpJgA8s"; "tn"; "uolFdx4oW" |]
            [| "Patient Age year"; ""; "OlF"; "P8G0yspJhB"; "C9"; "DWuOmgdx5"; "q" |]
            [|
                "Patient Age years"
                "XuO"
                "YhP9H0ySqk"
                "li"
                "85DXvOmGe"
                "9"
                "zTrLjCau"
            |]
         |],
         German,
         (14, 7, 3, 6),
         "14 85DXvOmGe, 7 G0xRpJgA8s, 3 AU, 6 uOmGdx5")
        ([|
            [| "Patient Age day"; "nVf96"; "o"; "bJ3A"; ""; "ZxR"; "0kSbJ3" |]
            [|
                "Patient Age days"
                "xRpIgA8r"
                "kScJ"
                "lFdw4"
                "8GAxRpJg"
                "9tnk"
                "WuolFdx"
            |]
            [|
                "Patient Age week"
                "t1kScK4BV"
                "uOlFd"
                "hP8G0ysp"
                "iC9t"
                "5DWuOmF"
                "6qX"
            |]
            [|
                "Patient Age weeks"
                "DXuOm"
                "qkhP9H0y"
                "rliC"
                "e85DXvO"
                "fy6"
                "2zTrLj"
            |]
            [| "Patient Age month"; "z6qYic9H"; "ATrL"; "nUeM6DX"; "oHf"; "bI2AUr"; "cv" |]
            [| "Patient Age months"; "52AU"; "63nVfM6"; "TQo"; "jRbJ3A"; "kE"; "7FZxr" |]
            [| "Patient Age year"; "Ecw4YVf"; "FZx"; "s0kSbJ"; "tN"; "gO8GZ"; "h" |]
            [| "Patient Age years"; "O8G"; "B9t1kS"; "CW"; "pXhb8"; "q"; "dL5Z" |]
         |],
         Dutch,
         (35, 7, 3, 5),
         "35 B9t1kS, 7 63nVfM6, 3 qkhP9H0y, 5 kScJ")
        ([|
            [| "Patient Age day"; "fz6qYic9H1"; "2A"; "3nUeM6DXv"; "Q"; "RbI2AUrL"; "" |]
            [| "Patient Age days"; "b5"; "c63nVfM6E"; "Z"; "0jRbJDAU"; ""; "O7FZxro" |]
            [|
                "Patient Age week"
                "lEcw4nVfN"
                "8"
                "9s0kSbJ3"
                ""
                "jgO8GZx"
                "khB9t0kScJ"
            |]
            [|
                "Patient Age weeks"
                "R"
                "hB9t1kSc"
                ""
                "5pXhb8G"
                "SqKic9t1lS"
                "TdL5CW"
            |]
            [|
                "Patient Age month"
                "qKiC9t1l"
                ""
                "ey6qXhP"
                "1zTrKiCat1"
                "2mUeL5"
                "PnHfy6qYh"
            |]
            [|
                "Patient Age months"
                ""
                "nHf96qY"
                "aI2WTrLjCa"
                "bv3mUe"
                "YwQnHfz7q"
                "ZjRaI"
            |]
            [|
                "Patient Age year"
                "wQoHfz7"
                "jRbI2AUrLj"
                "kE"
                "7FZwQoIfz"
                "8s0jRbJ2AU"
                "Vt"
            |]
            [| "Patient Age years"; "s0UR"; ""; "gO7"; "hB8s0kebJ3"; "4C"; "5pWgO82Zx" |]
         |],
         German,
         (0, 9, 0, 4),
         "9 bv3mUe, 4 0jRbJDAU")
        ([|
            [| "Patient Age day"; "TqKiC9"; "Ud"; "hey6q"; "4"; "52mU"; "" |]
            [| "Patient Age days"; "2m"; "PnHf9"; "Q"; "Dbv3"; ""; "rZj" |]
            [| "Patient Age week"; "YwQoH"; "Z"; "MkEc"; ""; "A8s"; "BVtnkEcw3n" |]
            [| "Patient Age weeks"; "8"; "VtNk"; ""; "JhB"; "K4CVtNlfcw"; "x5" |]
            [|
                "Patient Age month"
                "4CWt"
                "5pXgO8G"
                "SqKhB9t0"
                "Td74"
                "Ge85pXh"
                "H1V"
            |]
            [|
                "Patient Age months"
                "ey5pX"
                "1zSqKic9"
                "2mTd"
                "PnGey60"
                "QaH"
                "Dbu2mU"
            |]
            [| "Patient Age year"; "aI1zTrKi"; "bv2m"; "YSPnHfy"; "ZTQ"; "MGDbv3"; "N6" |]
            [| "Patient Age years"; "kDbv"; "7EYwQKH"; "8rZ"; "VsMkEb"; "Wf"; "JgA8s" |]
         |],
         Dutch,
         (66, 4, 0, 0),
         "66 7EYwQKH, 4 1zSqKic9")
        ([|
            [|
                "Patient Age day"
                "K4CWtN"
                "x5pXgO8GZ"
                "ySqkh"
                "lTd74CWu"
                "mGe8"
                "9H1ySqK"
            |]
            [|
                "Patient Age days"
                "Gey5pXhb8"
                "H1zSq"
                "u2mTdL5Z"
                ""
                "iQaH1zT"
                "jDbu2mUdL5"
            |]
            [| "Patient Age week"; "QaI1zTrKiC"; "Db"; "EYSPnHfy6"; "r"; "sMjDbv3m"; "" |]
            [| "Patient Age weeks"; "Mk"; "N7EYwQKHf"; "A"; "BVsMkEbv"; ""; "pJgA8sZ" |]
            [|
                "Patient Age month"
                "WQN7FZwQo"
                "J"
                "K3BVtNkE"
                ""
                "yRpJhb8"
                "lScK4YVtNl"
            |]
            [|
                "Patient Age months"
                "S"
                "TcK4CVtN"
                ""
                "H0ySqJh"
                "41lTdK4CWt"
                "ROmGex"
            |]
            [|
                "Patient Age year"
                "olTdL4CW"
                ""
                "P9H1VSq"
                "Cau2WTdL5C"
                "DXvPJG"
                "qYiQ9H1zT"
            |]
            [|
                "Patient Age years"
                ""
                "YiQaH1z"
                "LjDbu2mUOL"
                "M6EYvP"
                "z7rZiQaI1"
                "AUsMj"
            |]
         |],
         French,
         (31, 5, 1, 1),
         "31 LjDbu2mUOL, 5 months, 1 EYSPnHfy6, 1 ySqkh")
        ([|
            [| "Patient Age day"; "oWQN7FZ"; "pJg"; "cK3BVt"; "dx"; "0yRpJ"; "1" |]
            [| "Patient Age days"; "ySp"; "lTcK4C"; "mG"; "930yS"; "a"; "XROm" |]
            [| "Patient Age week"; "u1lTdL"; "vO"; "iP9H1"; "j"; "6DXv"; "" |]
            [| "Patient Age weeks"; "EX"; "rYiQa"; "O"; "PM6E"; ""; "2AU" |]
            [| "Patient Age month"; "z7rZT"; "A"; "nVfN"; ""; "bJ3"; "cw4oVfN71Y" |]
            [| "Patient Age months"; "J"; "w4oW"; ""; "kSc"; "lFdx4oWgN7"; "8G" |]
            [| "Patient Age year"; "Fdxr"; ""; "t1l"; "uOmFdx5ZWg"; "hP"; "iCat1lTNK" |]
            [| "Patient Age years"; "P9H0ySq"; "Cau"; "DXvO"; "qYSP9H1"; "rLF"; "eMGDXv" |]
         |],
         English,
         (51, 11, 4, 1),
         "51 P9H0ySq, 11 J, 4 EX, 1 oWQN7FZ")
        ([|
            [|
                "Patient Age day"
                "gz7rZTQ"
                "3AUsMGDbv3"
                "4nVfN6"
                "RoIgA7rZj"
                "SbJ3B"
                "Fcw4oVfN"
            |]
            [|
                "Patient Age days"
                "MJ3BVsMkEb"
                "zw4oWf"
                "AxRpJgA8s"
                "0kScK"
                "NlFd74oW"
                "O8G0"
            |]
            [|
                "Patient Age week"
                "lFdxro"
                "8G0yRpJhB"
                "9t1lS"
                "WuOmFdx5"
                "XhP9"
                "KiCat1l"
            |]
            [|
                "Patient Age weeks"
                "hP9H0ySqJ"
                "iCau1"
                "5DXROmGe"
                "6qYS"
                "TrLFCau"
                "UeM"
            |]
            [|
                "Patient Age month"
                "rLjCa"
                "eM6DXvPJ"
                "fz7q"
                "2AUrLjD"
                "3nVeM6EXvP"
                "QoIfz7"
            |]
            [| "Patient Age months"; "nV"; "oICz7rZiQ"; "b"; "cwqnVfN6"; ""; "0kRbJ3X" |]
            [|
                "Patient Age year"
                "xRoIgAurZ"
                "k"
                "lFcw4oVf"
                ""
                "9t0kScJ"
                "WuNlFdw4oW"
            |]
            [|
                "Patient Age years"
                "t"
                "uolFdx4o"
                ""
                "iB9t1lS"
                "5CWuOIFdx5"
                "6pXhPJ"
            |]
         |],
         French,
         (17, 1, 0, 2),
         "17 years, 1 fz7q, 2 AxRpJgA8s")
        ([|
            [| "Patient Age day"; "TrL"; "UeM6DXvPJG"; "Hf"; "I2AUrLjDa"; "v"; "wQoIfz7r" |]
            [| "Patient Age days"; "3nVPM6EYvP"; "Qo"; "RbJDAUsMj"; "E"; "FZxQoIga"; "" |]
            [| "Patient Age week"; "Zx"; "0kSbJ"; "N"; "O8GZ"; "B9t0k"; "C" |]
            [| "Patient Age weeks"; "9tn"; "WuolFd"; "Xh"; "KiB9t"; "L"; "y6pX" |]
            [| "Patient Age month"; "5DWuOm"; "6q"; "TrKiC"; "U"; "HBy6"; "" |]
            [| "Patient Age months"; "fy"; "2zTrL"; "3"; "QnHf"; ""; "Ebv" |]
            [| "Patient Age year"; "bI2AU"; "c"; "zwQo"; ""; "nkE"; "N7FZxQoIgz" |]
            [| "Patient Age years"; "k"; "7FZx"; ""; "VtN"; "WgO8FZxRLI"; "Jh" |]
         |],
         English,
         (82, 8, 0, 3),
         "82 k, 8 fy, 3 3nVPM6EYvP")
        ([|
            [| "Patient Age day"; "fz74YiQN"; "oy"; "c6xI4Ah"; "K"; "mhBys"; "KWCW" |]
            [|
                "Patient Age days"
                "HMpu"
                "4Yko0hBy60"
                "BTzuke4g"
                "w8s0k"
                "hBy60khP9"
                "4CzTN"
            |]
            [| "Patient Age week"; "nQb"; ""; "tNKE"; ""; "hey"; "41ztNliCw4" |]
            [| "Patient Age weeks"; "8FZx"; ""; "rHY"; "eb"; ""; "qQxr" |]
            [| "Patient Age month"; "dElT"; "jy83nU"; "dxrZ"; ""; "4Ljd"; "q71zTQ" |]
            [| "Patient Age months"; "fqZAjyHNRC"; "IbLNyXR"; "sXC"; ""; "NlF"; "3PNh" |]
            [| "Patient Age year"; "v3"; "wQKif"; "j"; "kEyR"; ""; "8r8" |]
            [| "Patient Age years"; "FZTQo"; "s"; "tNHD"; ""; "hAR"; "3KEB9t1kSc" |]
         |],
         Dutch,
         (47, 9, 1, 4),
         "47 s, 9 IbLNyXR, 1 week, 4 4Yko0hBy60")
    ]
    |> List.map (fun (terms, lang, (years, months, weeks, days), expected) ->
        test $"Age.toString returns {expected}" {
            let age =
                PatientData.Age.create
                    (years * 1<year>)
                    (Some(months * 1<month>))
                    (Some(weeks * 1<week>))
                    (Some(days * 1<day>))

            let actual = PatientText.Age.toString terms lang age

            Expect.equal actual expected $"Age.toString %A{terms} {lang} (%A{age}) should return {expected}."
        }
    )


[<Tests>]
let tests = testList "PatientText.Age.toString" toStringTests


/// A patient of an age in years, with the mark as an adult the server set, of a gender.
let patientOf (years: int option) mark gender : PatientData =
    { PatientData.empty with
        Age =
            years
            |> Option.map (fun y -> PatientData.Age.create (y * 1<year>) None None None)
        AdultMark = mark
        Gender = gender
    }


/// The patient terms with the sheet's English, Dutch and German. The French, Spanish and Italian are
/// left empty, so that a test in those languages gets the English fallback.
let patientRows =
    [|
        [| "Patient Age year"; "year"; "jaar"; ""; "Jahr"; ""; "" |]
        [| "Patient Age years"; "years"; "jaren"; ""; "Jahre"; ""; "" |]
        [| "Patient Age month"; "month"; "maand"; ""; "Monat"; ""; "" |]
        [| "Patient Age months"; "months"; "maanden"; ""; "Monate"; ""; "" |]
        [| "Patient Age week"; "week"; "week"; ""; "Woche"; ""; "" |]
        [| "Patient Age weeks"; "weeks"; "weken"; ""; "Wochen"; ""; "" |]
        [| "Patient Age day"; "day"; "dag"; ""; "Tag"; ""; "" |]
        [| "Patient Age days"; "days"; "dagen"; ""; "Tage"; ""; "" |]
        [| "Patient Age"; "Age"; "Leeftijd"; ""; "Alter"; ""; "" |]
        [| "Patient Weight"; "Weight"; "Gewicht"; ""; "Gewicht"; ""; "" |]
        [| "Patient Length"; "Length"; "Lengte"; ""; "Länge"; ""; "" |]
        [|
            "Patient GA Age"
            "Gest. Age"
            "Zwangerschapstermijn"
            ""
            "Schwangerschaftsalter"
            ""
            ""
        |]
        [| "Patient Male"; "Male"; "Man"; ""; "Männlich"; ""; "" |]
        [| "Patient Female"; "Female"; "Vrouw"; ""; "Weiblich"; ""; "" |]
        [| "Patient Unknown Gender"; "Unknown"; "Onbekend"; ""; "Unbekannt"; ""; "" |]
        [| "Patient Boy"; "Boy"; "Jongen"; ""; "Junge"; ""; "" |]
        [| "Patient Girl"; "Girl"; "Meisje"; ""; "Mädchen"; ""; "" |]
        [| "Patient Age And"; "and"; "en"; ""; "und"; ""; "" |]
        [| "Patient BSA"; "BSA"; "BSA"; ""; "KOF"; ""; "" |]
        [|
            "Patient Renal Function"
            "Renal function"
            "Nierfunctie"
            ""
            "Nierenfunktion"
            ""
            ""
        |]
        [|
            "Patient Renal Peritoneal Dialysis"
            "Peritoneal dialysis"
            "Peritoneale dialyse"
            ""
            "Peritonealdialyse"
            ""
            ""
        |]
    |]


/// The translation of a term from the patient rows, else its English.
let translate lang term =
    LocalizationText.getTerm patientRows lang term
    |> Option.defaultValue (PatientText.english term)


[<Tests>]
let genderWordTests =
    testList
        "PatientText.genderWord"
        [
            test "a marked patient of 17 is written as Man or Vrouw" {
                patientOf (Some 17) (AdultMark.MarkableAdult true) Male
                |> PatientText.genderWord (translate Dutch)
                |> Flip.Expect.equal "a man" "Man"
                patientOf (Some 17) (AdultMark.MarkableAdult true) Female
                |> PatientText.genderWord (translate Dutch)
                |> Flip.Expect.equal "a woman" "Vrouw"
            }

            test "a patient of 17 not marked is written as Jongen or Meisje" {
                patientOf (Some 17) (AdultMark.MarkableAdult false) Male
                |> PatientText.genderWord (translate Dutch)
                |> Flip.Expect.equal "a boy" "Jongen"
                patientOf (Some 17) (AdultMark.MarkableAdult false) Female
                |> PatientText.genderWord (translate Dutch)
                |> Flip.Expect.equal "a girl" "Meisje"
            }

            test "a patient of 18 is an adult, and a marked patient without an age too" {
                patientOf (Some 18) AdultMark.Adult Male
                |> PatientText.genderWord (translate Dutch)
                |> Flip.Expect.equal "18" "Man"
                patientOf None (AdultMark.MarkableAdult true) Female
                |> PatientText.genderWord (translate Dutch)
                |> Flip.Expect.equal "no age" "Vrouw"
            }

            test "the words follow the language" {
                patientOf (Some 5) (AdultMark.MarkableAdult false) Female
                |> PatientText.genderWord (translate German)
                |> Flip.Expect.equal "a girl" "Mädchen"
                patientOf (Some 5) (AdultMark.MarkableAdult false) UnknownGender
                |> PatientText.genderWord (translate Dutch)
                |> Flip.Expect.equal "unknown" "Onbekend"
            }

            test "without the sheet the words are English" {
                patientOf (Some 5) (AdultMark.MarkableAdult false) Male
                |> PatientText.genderWord PatientText.english
                |> Flip.Expect.equal "a boy" "Boy"
            }
        ]


[<Tests>]
let patientLineTests =
    testList
        "PatientText.toString"
        [
            let line lang renal =
                { patientOf (Some 5) (AdultMark.MarkableAdult false) Female with RenalFunction = renal }
                |> PatientText.toString patientRows lang false

            test "the gender, the BSA label and the renal function are written in the language" {
                let text = line German (Some PeritonealDialysis)

                for part in [ "Mädchen"; "KOF:"; "Nierenfunktion:"; "Peritonealdialyse" ] do
                    text.Contains part |> Flip.Expect.isTrue $"%s{part} in %s{text}"
            }

            test "the body surface area is the one the server sent" {
                let withWeightAndHeight =
                    { patientOf (Some 5) (AdultMark.MarkableAdult false) Female with
                        Weight = { PatientData.empty.Weight with Measured = Some 32000<gram> }
                        Height = { PatientData.empty.Height with Measured = Some 140<cm> }
                    }

                let text pat = pat |> PatientText.toString patientRows English false

                ({ withWeightAndHeight with BodySurfaceArea = Some 1.7m } |> text).Contains "BSA: 1.7 m2"
                |> Flip.Expect.isTrue "the value of the server"

                (withWeightAndHeight |> text).Contains "m2"
                |> Flip.Expect.isFalse "none without a value of the server"
            }

            test "the body surface area in Dutch has a decimal comma and all its decimals" {
                { PatientData.empty with BodySurfaceArea = Some 1.2345m }
                |> PatientText.toString patientRows Dutch false
                |> Flip.Expect.stringContains "LO: 1,2345 m2" ": 1,2345 m2"
            }

            test "without a renal function there is no renal label" {
                (line Dutch None).Contains "Nierfunctie" |> Flip.Expect.isFalse "no renal label"
            }

            test "a term without a row falls back to English" {
                let text = line French (Some PeritonealDialysis)

                for part in [ "Girl"; "BSA:"; "Renal function:"; "Peritoneal dialysis" ] do
                    text.Contains part |> Flip.Expect.isTrue $"%s{part} in %s{text}"
            }

        ]


[<Tests>]
let englishTests =
    testList
        "PatientText.english"
        [
            test "the English of every patient term is set" {
                for term in
                    [
                        Terms.``Patient Male``
                        Terms.``Patient Female``
                        Terms.``Patient Unknown Gender``
                        Terms.``Patient Renal Function``
                        Terms.``Patient Boy``
                        Terms.``Patient Girl``
                        Terms.``Patient Age And``
                        Terms.``Patient BSA``
                        Terms.``Patient Estimated``
                        Terms.``Patient Age``
                        Terms.``Patient Weight``
                        Terms.``Patient Length``
                        Terms.``Patient GA Age``
                        Terms.``Patient Age year``
                        Terms.``Patient Age years``
                        Terms.``Patient Age month``
                        Terms.``Patient Age months``
                        Terms.``Patient Age week``
                        Terms.``Patient Age weeks``
                        Terms.``Patient Age day``
                        Terms.``Patient Age days``
                    ] do
                    PatientText.english term |> Flip.Expect.notEqual $"default for {term}" $"{term}"
            }
        ]


[<Tests>]
let weightTextTests =
    testList
        "PatientText.weightText"
        [
            test "a weight has a decimal comma" {
                14500<gram>
                |> PatientText.weightText Dutch
                |> Flip.Expect.equal "14,5 kg" "14,5 kg"
            }

            test "a weight is rounded to three significant digits" {
                2456<gram>
                |> PatientText.weightText Dutch
                |> Flip.Expect.equal "2,46 kg" "2,46 kg"
            }

            test "a weight in English has a decimal point" {
                14500<gram>
                |> PatientText.weightText English
                |> Flip.Expect.equal "14.5 kg" "14.5 kg"
            }

            test "a whole weight has no decimals" {
                3000<gram> |> PatientText.weightText Dutch |> Flip.Expect.equal "3 kg" "3 kg"
            }
        ]


[<Tests>]
let weightOrUnknownTests =
    let withWeight measured estimated =
        { PatientData.empty with
            Weight =
                { PatientData.empty.Weight with
                    Measured = measured
                    Estimated = estimated
                }
        }

    testList
        "PatientText.weightOrUnknown"
        [
            test "the measured weight is written in the language" {
                withWeight (Some 14500<gram>) (Some 20000<gram>)
                |> Some
                |> PatientText.weightOrUnknown Dutch "onbekend"
                |> Flip.Expect.equal "the measured weight" "14,5 kg"
            }

            test "without a measured weight the estimated weight is written" {
                withWeight None (Some 20000<gram>)
                |> Some
                |> PatientText.weightOrUnknown Dutch "onbekend"
                |> Flip.Expect.equal "the estimated weight" "20 kg"
            }

            test "without a weight or a patient the text is unknown" {
                [ withWeight None None |> Some; None ]
                |> List.map (PatientText.weightOrUnknown Dutch "onbekend")
                |> Flip.Expect.equal "unknown twice" [ "onbekend"; "onbekend" ]
            }
        ]


let weightEstimateText measured estimated p3 p97 =
    PatientText.estimateText Dutch "geschat" PatientText.kilograms "kg" measured estimated p3 p97


let heightEstimateText measured estimated p3 p97 =
    PatientText.estimateText Dutch "geschat" float "cm" measured estimated p3 p97


let grams (n: int) = n * 1<gram> |> Some
let centimeters (n: int) = n * 1<cm> |> Some


/// The Dutch row of the term for an estimate, as the Localization sheet has it.
let estimatedTerm = [| [| "Patient Estimated"; "estimated"; "geschat"; ""; ""; ""; "" |] |]


let patientWith weight height : PatientData =
    { PatientData.empty with
        Weight = weight
        Height = height
    }


[<Tests>]
let weightInUseTests =
    testList
        "PatientText, the weight and height in use"
        [
            test "an estimate without a measurement is the value in use, with its range" {
                weightEstimateText None (grams 11000) (grams 8000) (grams 12000)
                |> Flip.Expect.equal "geschat 11 kg (8 - 12 kg)" (Some "geschat 11 kg (8 - 12 kg)")
            }

            test "an estimate without a measurement and without a range is the value in use" {
                weightEstimateText None (grams 11000) None None
                |> Flip.Expect.equal "geschat 11 kg" (Some "geschat 11 kg")
            }

            test "a measured weight keeps the range after it" {
                weightEstimateText (grams 10500) (grams 11000) (grams 8000) (grams 12000)
                |> Flip.Expect.equal "geschat: (8 - 12 kg)" (Some "geschat: (8 - 12 kg)")
            }

            test "a measured weight without a range keeps the estimate after it" {
                weightEstimateText (grams 10500) (grams 11000) None None
                |> Flip.Expect.equal "geschat: (11 kg)" (Some "geschat: (11 kg)")
            }

            test "no estimate and no measurement gives no text" {
                weightEstimateText None None None None |> Flip.Expect.isNone "nothing"
            }

            test "a weight keeps three significant digits" {
                weightEstimateText None (grams 2450) (grams 1980) (grams 3210)
                |> Flip.Expect.equal "2,45 kg" (Some "geschat 2,45 kg (1,98 - 3,21 kg)")
            }

            test "an estimated height without a measurement is the value in use, with its range" {
                heightEstimateText None (centimeters 78) (centimeters 73) (centimeters 83)
                |> Flip.Expect.equal "geschat 78 cm (73 - 83 cm)" (Some "geschat 78 cm (73 - 83 cm)")
            }

            test "a measured height keeps the range after it" {
                heightEstimateText (centimeters 80) (centimeters 78) (centimeters 73) (centimeters 83)
                |> Flip.Expect.equal "geschat: (73 - 83 cm)" (Some "geschat: (73 - 83 cm)")
            }

            test "the summary of a patient without measurements shows the estimated weight and height" {
                let weight: Weight =
                    {
                        EstimatedP3 = grams 8000
                        Estimated = grams 11000
                        EstimatedP97 = grams 12000
                        Measured = None
                        OutsideRange = None
                    }

                let height: Height =
                    {
                        EstimatedP3 = centimeters 73
                        Estimated = centimeters 78
                        EstimatedP97 = centimeters 83
                        Measured = None
                        OutsideRange = None
                    }

                let text = patientWith weight height |> PatientText.toString estimatedTerm Dutch false

                text |> Flip.Expect.stringContains "the weight" "geschat 11 kg (8 - 12 kg)"
                text |> Flip.Expect.stringContains "the height" "geschat 78 cm (73 - 83 cm)"
            }
        ]


/// An age of years, months, weeks and days.
let ageOf (y, m, w, d) =
    PatientData.Age.create (y * 1<year>) (Some(m * 1<month>)) (Some(w * 1<week>)) (Some(d * 1<day>))


[<Tests>]
let ageWordTests =
    testList
        "PatientText age words"
        [
            let patient =
                { PatientData.empty with
                    Age = Some(ageOf (6, 2, 0, 3))
                    Weight = { PatientData.empty.Weight with Measured = Some 20000<gram> }
                    Height = { PatientData.empty.Height with Measured = Some 115<cm> }
                }

            test "an age is written in the language" {
                ageOf (6, 2, 0, 3)
                |> PatientText.Age.toString patientRows Dutch
                |> Flip.Expect.equal "Dutch" "6 jaren, 2 maanden, 3 dagen"
            }

            test "an age without a translation is written in English" {
                ageOf (0, 1, 2, 1)
                |> PatientText.Age.toString patientRows French
                |> Flip.Expect.equal "English" "1 month, 2 weeks and 1 day"
            }

            test "an age without the sheet is written in English" {
                ageOf (1, 0, 0, 0)
                |> PatientText.Age.toString [||] Dutch
                |> Flip.Expect.equal "English" "1 year"
            }

            test "the gestational age is written in the language, else in English" {
                let ga =
                    {
                        Weeks = 32<week>
                        Days = 4<day>
                    }

                PatientText.Age.gestAgeToString patientRows German ga
                |> Flip.Expect.equal "German" "32 Wochen 4 Tage"

                PatientText.Age.gestAgeToString patientRows Spanish ga
                |> Flip.Expect.equal "English" "32 weeks 4 days"
            }

            test "the labels of the patient line are written in the language, else in English" {
                let dutch = patient |> PatientText.toString patientRows Dutch false
                let french = patient |> PatientText.toString patientRows French false

                for part in [ "Leeftijd:"; "6 jaren, 2 maanden, 3 dagen"; "Gewicht:"; "Lengte:" ] do
                    dutch |> Flip.Expect.stringContains $"%s{part} in Dutch" part

                for part in [ "Age:"; "6 years, 2 months, 3 days"; "Weight:"; "Length:" ] do
                    french |> Flip.Expect.stringContains $"%s{part} in French" part
            }

            test "no patient line holds an option" {
                for lang in [ English; Dutch; French; German; Spanish; Italian ] do
                    let text = patient |> PatientText.toString patientRows lang false

                    text.Contains "Some(" |> Flip.Expect.isFalse $"no Some in %s{text}"
                    text.Contains "None" |> Flip.Expect.isFalse $"no None in %s{text}"
            }
        ]
