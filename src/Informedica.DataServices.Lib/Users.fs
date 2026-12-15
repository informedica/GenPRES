namespace Informedica.DataServices.Lib


/// Maps a user of the source to a registered user: full name, role and mail address. Pure.
module Users =

    open System


    /// What the source says about a login.
    type RegisteredUser =
        {
            /// The first and last name; the login when the source has no name.
            FullName: string
            /// The role of the user, from the user types of the user.
            Role: Role
            /// None when the source has no mail address.
            MailAddress: string option
        }


    /// The login to look up for a login of the identity provider: the part before @ of a user principal name, the
    /// part after \ of a domain login, trimmed.
    let normalizeLogin (login: string) =
        let login = if isNull login then "" else login.Trim()

        let login =
            match login.LastIndexOf '\\' with
            | -1 -> login
            | i -> login.Substring(i + 1)

        match login.IndexOf '@' with
        | -1 -> login
        | i -> login.Substring(0, i)


    /// The role of a user with these user types, by the roles of the user types in the settings: prescriber when one
    /// of the user types is a prescriber type, else reader when one is a reader type. None when no user type of the
    /// user is in the settings.
    let role (settings: Mapping.Settings) userTypes =
        let roleOf userType =
            settings.UserTypes
            |> List.tryFind (fun (name, _) -> Mapping.normalize name = Mapping.normalize userType)
            |> Option.map snd

        let roles = userTypes |> List.choose id |> List.choose roleOf

        if roles |> List.contains Role.Prescriber then
            Some Role.Prescriber
        elif roles |> List.contains Role.Reader then
            Some Role.Reader
        else
            None


    /// Maps the rows found for a login to a registered user. None when no active user has the login, when more than one
    /// active user has it, or when the user has no role.
    let toRegisteredUser settings (rows: UserRow list) =
        match
            rows
            |> List.filter (fun u -> not u.IsDeleted && not u.IsServiceUser)
            |> List.groupBy _.UserId
        with
        | [ _, (u :: _ as userRows) ] ->
            userRows
            |> List.map _.UserType
            |> role settings
            |> Option.map (fun role ->
                {
                    FullName =
                        match Mapping.fullName u.FirstName u.LastName with
                        | "" -> u.Login
                        | name -> name
                    Role = role
                    MailAddress =
                        u.Mail
                        |> Option.map _.Trim()
                        |> Option.filter (String.IsNullOrWhiteSpace >> not)
                }
            )
        | _ -> None
