module UsersTests

open Expecto
open Expecto.Flip
open Informedica.DataServices.Lib


let settings = MappingTests.settings


let user =
    {
        UserId = 1
        Login = "UMCU\\pjansen"
        FirstName = Some "Piet"
        LastName = Some "Jansen"
        UserType = Some "Artsen"
        Mail = Some " p.jansen@example.org "
        IsDeleted = false
        IsServiceUser = false
    }


[<Tests>]
let tests =
    testList
        "Users"
        [
            test "a login of the identity provider is normalized to the bare login" {
                [ "pjansen@umcutrecht.nl"; "UMCU\\pjansen"; " pjansen "; ""; null ]
                |> List.map Users.normalizeLogin
                |> Expect.equal "bare" [ "pjansen"; "pjansen"; "pjansen"; ""; "" ]
            }

            test "an Artsen user is a prescriber with full name and mail" {
                [ user ]
                |> Users.toRegisteredUser settings
                |> Expect.equal
                    "prescriber"
                    (Some
                        {
                            Users.FullName = "Piet Jansen"
                            Users.Role = Role.Prescriber
                            Users.MailAddress = Some "p.jansen@example.org"
                        })
            }

            test "the role of a user type is read from the settings, trimmed and without case" {
                [ Some " artsen "; Some "VERPLEEGKUNDIGEN"; Some "Beheerders"; None ]
                |> List.map (List.singleton >> Users.role settings)
                |> Expect.equal "roles" [ Some Role.Prescriber; Some Role.Reader; None; None ]
            }

            test "a prescriber type among other user types makes a prescriber" {
                [
                    { user with UserType = Some "Verpleegkundigen" }
                    { user with UserType = Some "Beheerders" }
                    user
                ]
                |> Users.toRegisteredUser settings
                |> Option.map _.Role
                |> Expect.equal "prescriber" (Some Role.Prescriber)
            }

            test "a user without a listed user type, or without a profile, is not registered" {
                [ { user with UserType = Some "Beheerders" } ]
                |> Users.toRegisteredUser settings
                |> Expect.isNone "an unlisted user type"

                [ { user with UserType = None } ]
                |> Users.toRegisteredUser settings
                |> Expect.isNone "no profile"
            }

            test "deleted and service users are not registered" {
                [ { user with IsDeleted = true } ]
                |> Users.toRegisteredUser settings
                |> Expect.isNone "deleted"

                [ { user with IsServiceUser = true } ]
                |> Users.toRegisteredUser settings
                |> Expect.isNone "service user"
            }

            test "a login of two active users is not registered" {
                [
                    user
                    { user with
                        UserId = 2
                        FirstName = Some "Pieter"
                    }
                ]
                |> Users.toRegisteredUser settings
                |> Expect.isNone "two users"
            }

            test "without a name the login is the full name, without mail no address" {
                match
                    Users.toRegisteredUser
                        settings
                        [
                            { user with
                                FirstName = None
                                LastName = Some " "
                                Mail = None
                            }
                        ]
                with
                | Some u ->
                    u.FullName |> Expect.equal "login" "UMCU\\pjansen"
                    u.MailAddress |> Expect.isNone "no mail"
                | None -> failtest "a user"
            }
        ]
