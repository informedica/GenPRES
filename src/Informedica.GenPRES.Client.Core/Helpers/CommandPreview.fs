namespace Informedica.GenPRES.Client.Core.Helpers

/// Returns the order context as a command will change it, shown while the request runs. Returns the unchanged context
/// when the preview fails.
module CommandPreview =

    open Informedica.GenPRES.Shared.Api


    /// Returns the context as the command changes it, or the unchanged context when the preview fails.
    let shown cmd ctx =
        match OrderViewCommand.preview cmd ctx with
        | Ok changed -> changed
        | Error _ -> ctx
