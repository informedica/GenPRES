# A Session ends out from under the User

UC-8. The Server cannot reach a Client, so a Session that ends while nobody is looking cannot
be announced. The screen goes on looking alive. User A finds out at their next action.

The code has three endings that happen to a User: the same login opening a Session elsewhere,
the wrong-PIN limit ([uc-05](uc-05-workstation-takeover.md)), and a Session left idle for the
idle lifetime, an hour unless the site sets another. Nothing ends a Session for being old. This
page draws the first; an idle Session is told the same way, at the request that ends it.

Precondition: [uc-03](uc-03-prescribe-and-sign.md) step 1, an open Session with unsigned work
on screen.

```mermaid
sequenceDiagram
    actor A as User A
    participant C1 as A's Client (old tab)
    participant S as GenPRES Server
    participant D as GenPRES Database (stub)
    participant C2 as A's Client (new browser)

    Note over A,C1: uc-03 step 1: unsigned work on screen

    Note over A,C2: step 1, A launches again elsewhere (uc-01)
    A->>C2: launches from MainEHR
    C2->>S: GET /callback
    S->>D: Session.openWith (ses-002, login A): ses-001 removed and marked SupersededByLaunch
    S-->>C2: 302 #35;/session + cookie ses-002
    Note over C1: the old tab cannot be told. The screen still shows what it last heard.

    Note over A,C1: step 2, A comes back to the old tab and acts
    A->>C1: prescribes
    C1->>S: processOrderContext {Opened = ses-001's token} (cookie ses-001)
    S->>D: Session.seen: no Session under ses-001, a mark for it
    S-->>C1: Reply {Response, Notice = Ended SupersededByLaunch}
    Note over C1: the gate: "Your session was ended: a newer launch...", the patient and the cart cleared
    C1->>S: processSession CloseSession
    S->>D: the mark dropped, the cookie deleted
    Note over C1: the gate offers a relaunch, or continue without launch

    Note over C1,C2: step 3, no carry-over: C2 is another browser, and C11 joins only the tabs of one browser profile. The unsigned work of the old tab is gone.
```

A reload of the old tab instead of an action asks `GetSession`, which answers
`SessionEnded SupersededByLaunch` and ends the same way.

## Reading it

**Nothing pushes.** The Client-to-Server edge goes one way, so the Session ends silently and
A learns at their own next request, whichever member it is: the ending rides on the reply of a
computing request as `Reply.Notice`, and on `GetSession` as its answer. The computing request
is still answered; the ending is told next to the result.

**Being told is being acknowledged.** The design keeps the notice owed until A, from a fresh
launched Session, says they have seen it, and has the refused old tab discharge nothing. The
code has the Client acknowledge at once: on `Ended` it shows the gate and sends
`CloseSession`, which drops the mark. Whoever is at the old tab, A or the next person at the
workstation, sees the notice and discharges it.

**Nothing is told at the next launch.** The new browser's launch reads no marks, and by the
time A relaunches from the old tab the mark is gone. The notice is the gate on the old tab, and
nothing else.

**The carry-over runs between the tabs of one browser profile.** The design has the new tab
read the old tab's cart, same User and same Patient only. The code does this over edge C11, a
`BroadcastChannel` that joins only the tabs of one browser profile
([actors-and-edges](actors-and-edges.md)). From another browser, as drawn above, nothing can be
carried over, and the cart of the superseded Session is cleared when the gate shows. A relaunch
in a new tab of the same browser profile is drawn below
([#518](https://github.com/informedica/GenPRES/issues/518)).

## A relaunch in a new tab of the same browser profile

The tabs of one browser profile share the cookie. A launch in a new tab opens a new Session, and
the cookie of every tab now names it. The old tab still holds the OpenedToken of the old Session,
so the Server answers its next request with `InactiveTab`: another tab has the Session. That tab
keeps the patient and the cart, so it can hand the cart over.

```mermaid
sequenceDiagram
    actor A as User A
    participant C1 as A's Client (old tab)
    participant S as GenPRES Server
    participant C3 as A's Client (new tab, same browser profile)

    Note over A,C1: uc-03 step 1: unsigned work on screen

    Note over A,C3: step 1, A launches again in a new tab (uc-01)
    A->>C3: launches from MainEHR
    C3->>S: GET /callback (cookie ses-001)
    S-->>C3: 302 #35;/session + cookie ses-002, for every tab of the browser profile
    C3-->>C1: C11 Asking (A, the Patient)

    Note over C1: step 2, the old tab answers and checks its token
    C1-->>C3: C11 Holding (orders: 2)
    C1->>S: processSession CheckToken (ses-001's token, cookie ses-002)
    S-->>C1: InactiveTab
    Note over C1: the gate: another tab has the Session. The patient and the cart stay; requests are dropped

    Note over A,C3: step 3, the carry-over
    Note over C3: the offer, shown while the cart of the new tab is unchanged
    A->>C3: Take over
    C3-->>C1: C11 Requesting
    C1-->>C3: C11 Handover (the orders and the totals norms)
    C3->>S: processOrderPlan Open: the carried orders on the patient data of ses-002
    S-->>C3: the order plan with the carried orders, unsigned
    C3->>S: processOrderPlan: the update to the current patient data, every order calculated again
    S-->>C3: the order plan, calculated again
    C3-->>C1: C11 Opened
    Note over C1: the cart cleared
```

**The old tab gives the orders to one new tab at a time.** It keeps them until the new tab tells that they
opened. When they do not open, or the old tab declines because a request of its own order plan
is out, the new tab asks again. When the new tab closes or reloads before the orders opened, it
posts `Closed`, and the old tab keeps the orders for the next new tab.

**Only the cart is carried**, and only into a cart that is unchanged since it opened: empty, or
the signed order plan as it opened. The carried orders are fresh prescribing on the patient data
of the new Session, with no claim on the old stamps. Nothing is stored in the browser: the
messages of C11 are not kept.

**A Session that ends forgets the offer.** When the Session of the new tab ends, other than by
another tab taking it over, the new tab forgets the offer, so it cannot show for the next
patient.

**A restart forgets the Session, unless the store is set.** The design has a Session's standing
live in its record, so that a restart ends nothing (Rule 32). With
`GENPRES_DB_CONNECTION` set this holds: the cookie still names the Session, the server reads it
back from the file with its ending, its credential and what it opened with, and a second server
reads the same. Without the key the record is the process's memory, and after a restart the
cookie names no Session, `GetSession` answers `SessionResp None`, and the Client opens
anonymously, without a notice, the cart of the old Session gone with the page. The production
engine is still to be chosen ([#516](https://github.com/informedica/GenPRES/issues/516)).

## Not built

- The absolute lifetime (Rule 10), and the request that ends its own Session past it
  (Rule 41) ([#825](https://github.com/informedica/GenPRES/issues/825)). The idle half is
  built: every request but a close first ends a Session not seen for the idle lifetime, and is
  told the ending ([#1061](https://github.com/informedica/GenPRES/issues/1061)).
- The notice at the next launch, and the acknowledgement only A can give (Rule 11;
  [session-endings](session-endings.md)).
- The carry-over of unsigned work from another browser, or from another browser profile.
- The carry-over after an ending that the Server tells the old tab: a newer launch elsewhere,
  the idle lifetime or the PIN limit. The old tab clears its patient and its cart at the gate,
  so nothing is left to carry. Only a tab told `InactiveTab` keeps its cart.
- The audit of a Session superseded by a newer launch, and of the refusal it is told (Rule 46).
  A close and the PIN limit are audited on the SQLite store, since each writes an ending; a
  supersession writes none — the newer Session is what tells it — so there is nothing to audit
  it from.
- An upgrade that serves open Sessions by the version they opened on: one version runs.

---

Read off `Session.openWith`, `Session.seen`, `Session.find` and `Session.close` in
`src/Informedica.GenPRES.Server/ServerApi.Session.fs`, `StubDatabase.idleFirst` in
`ServerApi.StubAdapters.fs`, `Compute.bound` in
`ServerApi.Compute.fs`, and `Resumed` and the handling of `RecordNotice.Ended` in
`SessionMachine.fs` in `src/Informedica.GenPRES.Client.Core/StateMachines/`. The carry-over is read off `CarryOverMachine.fs`,
`CarryOverPolicy.fs` and the `CarryOver` lane in `Lanes.fs` in
`src/Informedica.GenPRES.Client.Core/`, and `TabChannel.fs` in `src/Informedica.GenPRES.Client/`.
The design is UC-8 in [`Integration.fsx`](Integration.fsx),
whose `PriorSessionNotice` and `AckSessionNotice` have no counterpart in the code.
