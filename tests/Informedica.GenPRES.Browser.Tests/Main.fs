module Informedica.GenPRES.Browser.Tests.Main


open Expecto
open Microsoft.Playwright


[<EntryPoint>]
let main argv =
    // Playwright installs Chromium when it is missing and does nothing when Chromium is there.
    let installed = Program.Main [| "install"; "chromium" |]

    if installed <> 0 then
        installed
    else
        let result = runTestsInAssemblyWithCLIArgs [] argv

        // The browser exists only when a test started it.
        if Browser.browser.IsValueCreated then
            Browser.browser.Value.CloseAsync().GetAwaiter().GetResult()

        result
