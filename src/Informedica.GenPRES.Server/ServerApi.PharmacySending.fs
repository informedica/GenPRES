namespace ServerApi


/// Makes the PDF files of a pharmacy document set and sends them to the pharmacy.
module PharmacySending =

    open FsToolkit.ErrorHandling
    open Informedica.GenOrder.Lib


    /// Why a document set was not sent.
    [<RequireQualifiedAccess>]
    type SendError =
        /// A document of the set cannot be made.
        | NotCreated of Types.PharmacyDocumentError
        /// The pharmacy port did not accept the message, with the reason.
        | NotSent of reason: string


    /// Makes the PDF files of the document set for a signed version. The preparation protocols of the NICU set are
    /// numbered in the order of the plan. Only the NICU set uses productLabel and only the PICU set uses rules, the
    /// solution rules for the patient. The bed is an empty string when it is not known. Returns an error when a
    /// document cannot be made.
    let filesOf productLabel rules printedAt identity bed set (version: OrderPlanVersion) =
        match set with
        | PharmacyDocumentSet.Nicu ->
            version.Plan
            |> ParenteralOverview.create
                productLabel
                printedAt
                identity
                bed
                version.No
                version.SignedBy.DisplayName
                version.SignedAt
            |> Result.map (fun overview ->
                [
                    {
                        FileName = "werkbrief.pdf"
                        Content = overview |> ParenteralOverviewPdf.render
                    }

                    for i, protocol in overview.Medication |> List.indexed do
                        {
                            FileName = $"vtgm-%i{i + 1}.pdf"
                            Content = protocol |> PreparationProtocolPdf.render
                        }
                ]
            )
        | PharmacyDocumentSet.Picu ->
            version.Plan
            |> PicuTpn.create rules printedAt identity bed version.No version.SignedBy.DisplayName version.SignedAt
            |> Result.map (fun letter ->
                [
                    {
                        FileName = "tpn.pdf"
                        Content = letter |> PicuTpnPdf.render
                    }
                ]
            )


    /// Returns the subject of the message: the document set and the version number, without patient data.
    let subjectOf set (version: OrderPlanVersion) =
        let name =
            match set with
            | PharmacyDocumentSet.Nicu -> "NICU werkbrief en VTGM"
            | PharmacyDocumentSet.Picu -> "PICU TPN"

        $"GenPRES %s{name}, versie %i{version.No}"


    /// Sends the documents of the set for a signed version as a single message through the port. When a document cannot
    /// be made, nothing is sent.
    let send port productLabel rules printedAt identity bed set version =
        asyncResult {
            let! files =
                version
                |> filesOf productLabel rules printedAt identity bed set
                |> Result.mapError SendError.NotCreated

            return!
                port.deliver
                    {
                        Set = set
                        Subject = version |> subjectOf set
                        Files = files
                    }
                |> AsyncResult.mapError SendError.NotSent
        }
