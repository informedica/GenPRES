/// Sending the pharmacy documents of an order plan version, and the stub outbox. The orders are the cases of the
/// GenORDER tests.
module Informedica.GenPRES.Server.Tests.PharmacySendingTests

open System.Text
open System.Text.RegularExpressions
open Expecto
open Expecto.Flip
open Informedica.GenOrder.Lib
open Informedica.GenOrder.Lib.Types
open PharmacyDocumentTests
open PreparationProtocolPdfTests
open ServerApi


/// Makes version 3 of an order plan with the orders, for a patient of 10 kg.
let versionOf orders : OrderPlanVersion =
    {
        Id = "plan-3"
        No = 3
        PatientId = ProtocolCases.identity.Id
        Base = None
        SignedBy =
            {
                UserId = "dr-test"
                DisplayName = "Dr. Test"
            }
        SignedAt = ProtocolCases.signedAt
        Plan = { planOf orders with PatientData = LetterCases.ofWeight 10m }
        Verified = true
        EhrPatient = None
    }


/// A NICU plan with a flush, a TPN and two continuous medication orders.
let nicuVersion =
    lazy
        (versionOf
            [
                OverviewCases.nutrition NutritionCategory.ContinuousFlush OverviewCases.arterial
                OverviewCases.nutrition NutritionCategory.TPN OverviewCases.tpn
                for case in ProtocolCases.cases |> List.take 2 do
                    OrderCategory.Medication, ProtocolCases.scenarioOf case
            ])


/// A PICU plan with a TPN and lipids.
let picuVersion = lazy (versionOf [ LetterCases.tpn.Value; LetterCases.lipids.Value ])


/// Sends the documents of the set through the port and returns the result.
let sendTo port set version =
    version
    |> PharmacySending.send
        port
        ProtocolCases.productLabel
        PicuCases.rulesC
        ProtocolCases.printedAt
        ProtocolCases.identity
        ProtocolCases.bed
        set
    |> Async.RunSynchronously


/// Sends the documents of the set to a new outbox and returns the result with the messages in the outbox.
let sendToOutbox set version =
    let outbox = StubPharmacy.make ()
    let result = version |> sendTo outbox.port set
    result, outbox.sent ()


/// Returns the set and the subject of a message, with the name and the PDF title of each file.
let summaryOf message =
    message.Set,
    message.Subject,
    message.Files
    |> List.map (fun file -> file.FileName, file.Content |> readPdf |> fst)


/// Sends the documents of the set to a new outbox and returns the content of the pages of each file.
let sentPages set version =
    version
    |> sendToOutbox set
    |> snd
    |> List.collect _.Files
    |> List.map (_.Content >> readPdf >> snd)


[<Tests>]
let pharmacySendingTests =
    testList
        "PharmacySending.send"
        [
            test "the NICU set is a single message with the overview, then a protocol for each medication order" {
                let result, messages = nicuVersion.Value |> sendToOutbox PharmacyDocumentSet.Nicu
                result |> Expect.equal "sent" (Ok())

                messages
                |> List.map summaryOf
                |> Expect.equal
                    "the message"
                    [
                        (PharmacyDocumentSet.Nicu,
                         "GenPRES NICU werkbrief en VTGM, versie 3",
                         [
                             "werkbrief.pdf", "Werkbrief 1234567"
                             "vtgm-1.pdf", "VTGM alprostadil 1234567"
                             "vtgm-2.pdf", "VTGM adrenaline 1234567"
                         ])
                    ]
            }

            test "the PICU set is a single message with the TPN letter" {
                let result, messages = picuVersion.Value |> sendToOutbox PharmacyDocumentSet.Picu
                result |> Expect.equal "sent" (Ok())

                messages
                |> List.map summaryOf
                |> Expect.equal
                    "the message"
                    [
                        (PharmacyDocumentSet.Picu, "GenPRES PICU TPN, versie 3", [ ("tpn.pdf", "TPN-brief 1234567") ])
                    ]
            }

            test "the documents of the NICU set are printed with the print time and the signing time" {
                let expected =
                    nicuVersion.Value.Plan
                    |> ParenteralOverview.create
                        ProtocolCases.productLabel
                        ProtocolCases.printedAt
                        ProtocolCases.identity
                        ProtocolCases.bed
                        3
                        "Dr. Test"
                        ProtocolCases.signedAt
                    |> Result.map (fun overview ->
                        (overview |> ParenteralOverviewPdf.render)
                        :: (overview.Medication |> List.map PreparationProtocolPdf.render)
                        |> List.map (readPdf >> snd)
                    )

                Ok(nicuVersion.Value |> sentPages PharmacyDocumentSet.Nicu) = expected
                |> Expect.isTrue "the same pages"
            }

            test "the letter of the PICU set is printed with the print time and the signing time" {
                let expected =
                    picuVersion.Value.Plan
                    |> PicuTpn.create
                        PicuCases.rulesC
                        ProtocolCases.printedAt
                        ProtocolCases.identity
                        ProtocolCases.bed
                        3
                        "Dr. Test"
                        ProtocolCases.signedAt
                    |> Result.map (fun letter -> [ letter |> PicuTpnPdf.render |> readPdf |> snd ])

                Ok(picuVersion.Value |> sentPages PharmacyDocumentSet.Picu) = expected
                |> Expect.isTrue "the same pages"
            }

            test "a set with a document that cannot be made sends nothing" {
                [ (OrderCategory.Medication, solvedInfusion.Value) ]
                |> versionOf
                |> sendToOutbox PharmacyDocumentSet.Picu
                |> Expect.equal
                    "not created, and an empty outbox"
                    (PharmacyDocumentKind.Tpn
                     |> PharmacyDocumentError.NoOrders
                     |> PharmacySending.SendError.NotCreated
                     |> Error,
                     [])
            }

            test "the port of a server without a route to the pharmacy refuses the message with its reason" {
                picuVersion.Value
                |> sendTo Adapters.pharmacyDisabled PharmacyDocumentSet.Picu
                |> Expect.equal
                    "not sent"
                    ("this server has no route to the pharmacy"
                     |> PharmacySending.SendError.NotSent
                     |> Error)
            }
        ]


[<Tests>]
let stubPharmacyTests =
    let message subject fileNames =
        {
            Set = PharmacyDocumentSet.Nicu
            Subject = subject
            Files =
                fileNames
                |> List.map (fun name ->
                    {
                        FileName = name
                        Content = Encoding.ASCII.GetBytes name
                    }
                )
        }

    let messages = [ message "first" [ "a.pdf" ]; message "second" [ "b.pdf"; "c.pdf" ] ]

    testList
        "StubPharmacy"
        [
            test "the outbox lists the messages in the order they were sent" {
                let outbox = StubPharmacy.make ()
                outbox.sent () |> Expect.isEmpty "nothing yet"

                for message in messages do
                    message
                    |> outbox.port.deliver
                    |> Async.RunSynchronously
                    |> Expect.equal "accepted" (Ok())

                outbox.sent () |> Expect.equal "oldest first" messages
            }

            test "a file is found by the numbers of the message and the file" {
                let nameOf (m, f) = messages |> StubPharmacy.fileOf m f |> Option.map _.FileName

                [ 0, 0; 1, 1; 0, 1; 2, 0; -1, 0 ]
                |> List.map nameOf
                |> Expect.equal "the files" [ Some "a.pdf"; Some "c.pdf"; None; None; None ]
            }

            test "the page lists the messages newest first, with a link to each file" {
                Regex.Matches(messages |> StubPharmacy.page, "href=\"([^\"]+)\"")
                |> Seq.map _.Groups[1].Value
                |> Seq.toList
                |> Expect.equal "the links" [ "/stub/pharmacy/1/0"; "/stub/pharmacy/1/1"; "/stub/pharmacy/0/0" ]
            }

            test "the page is HTML-encoded, and says when nothing was sent" {
                StubPharmacy.page []
                |> Expect.stringContains "empty" "Nothing sent to the pharmacy yet."

                let page = [ message "TPN <b>" [ "a&b.pdf" ] ] |> StubPharmacy.page
                page |> Expect.stringContains "the subject" "TPN &lt;b&gt;"
                page |> Expect.stringContains "the file name" "a&amp;b.pdf"
            }
        ]
