-- The session store schema for SQLite. Every table is append-only: no row is ever updated. The
-- kept tables (order plan, sessions, credentials, audit, pharmacy sends) refuse a delete as well;
-- the launch rows and the rows in flight (notices, challenges, answers) may be deleted by a sweep.
-- The triggers at the end hold that rule. Times are unix ms; JSON is text under its own structure
-- version.


-- The clinical store: every order plan version, never changed. The identity columns are
-- authoritative, so a row whose JSON a release cannot read keeps its place and its identity.
-- The order plan itself, the patient it was signed on included, is the JSON Dto of the
-- domain's OrderPlanVersion, under the JSON structure version it was written with.
-- signed_at holds Unix milliseconds; the JSON holds the full ticks. A readable entry takes
-- every value from the JSON; the columns serve the entry that cannot be read.
-- Whom a version names: a version signed with an identified patient carries the patient's name
-- and birthdate, all four present or all four null. The EHR data read at the signing is JSON
-- under its own structure version, both columns present or both null.
create table order_plan (
    id                     integer primary key,
    version_id             text not null unique,
    no                     integer not null,
    patient_id             text not null,
    base                   text null,        -- the version_id it was built on
    signed_by_user_id      text not null,
    signed_by_display_name text not null,
    signed_at              integer not null, -- unix ms
    verified               integer not null, -- 0 | 1: the platform's reading at the challenge
    json_version           integer not null, -- the JSON structure version of plan
    plan                   text not null,    -- json: OrderPlanVersion.Dto, the order plan alone
    ehr_json_version       integer null,
    ehr_data               text null,        -- json: the EHR data read at the signing
    patient_name           text null,
    birth_year             integer null,
    birth_month            integer null,
    birth_day              integer null,
    unique (patient_id, no),                 -- also the index for loading by patient
    check ((ehr_json_version is null) = (ehr_data is null)),
    check (
        (patient_name is null and birth_year is null and birth_month is null and birth_day is null)
        or (patient_name is not null and birth_year is not null and birth_month is not null
            and birth_day is not null)
    )
);


-- One row per Launch, written before the identity hop; what its callback came to is a second
-- row, written once. Both stay: past the Launch's expiry they load as absent.
create table launch_record (
    nonce       text primary key,
    state       text not null unique,   -- the callback finds the record by it
    patient_id  text not null,
    public_key  text not null,          -- the browser's key; a repeat with it is a retry
    expiry      integer not null        -- unix ms, the Launch's own
);

create table launch_outcome (
    nonce       text primary key references launch_record (nonce),
    outcome     text not null,          -- opened | refused:<word> | enrolling
    session_id  text null,              -- the Session an open named
    attempt     text null,              -- the attempt a suspended launch named
    at          integer not null        -- unix ms
);

-- One row per open, never changed. Only the newest row of a login can be its open Session,
-- and it is unless an ending names it: newest by this id, never by a clock, and chosen
-- before the ending is read, so that an older row never comes back when a newer one ends.
create table session (
    id             integer primary key,  -- the engine's own order of the opens
    session_id     text not null unique,
    login          text null,
    user_id        text null,
    user_display   text null,
    user_role      text null,
    patient_id     text null,
    key_thumbprint text null,            -- the key the browser signs with
    opened_at      integer not null      -- unix ms
);
create index ix_session_login on session (login, id);

-- What the Session opened with and the token that names it: written at the open, at a version
-- opened, at a refresh that read the EHR and at a commit. The newest row counts, and its act
-- tells a resume whether a sign was the latest thing that happened. version_id is what it
-- opened with, a version that can be read; head_id is the head it saw, whatever its case, so a
-- Session that opened on a head it cannot read opens from nothing and still holds that head.
-- Both name order_plan rows, from which the loader rebuilds the head. No patient data: the
-- patient shown is computed from the EHR data, the head and the date. The EHR data is the core
-- patient as read, under its own structure version; null for a Session that opened on none.
create table session_opened_with (
    id               integer primary key,
    session_id       text not null references session (session_id),
    act              text not null check (act in ('opened', 'version', 'refresh', 'signed')),
    version_id       text null,          -- null: from nothing
    head_id          text null,          -- null: the patient had no order plan version
    opened_token     text null,          -- null: a Session without one
    at               integer not null,   -- unix ms
    ehr_json_version integer null,
    ehr_data         text null,
    check ((ehr_json_version is null) = (ehr_data is null))
);
-- as for the heartbeats: the newest row of one Session, not a scan of every row
create index ix_session_opened_with on session_opened_with (session_id, id);

-- A request from the Session, one row each. All stay; the loader reads the newest, which the
-- index makes a lookup instead of a scan of every Session's history.
create table session_seen (
    id         integer primary key,
    session_id text not null references session (session_id),
    at         integer not null          -- unix ms
);
create index ix_session_seen on session_seen (session_id, id);

-- The endings that are acts. A supersession is no row: it is read off a newer session row of
-- the same login.
create table session_ending (
    session_id text primary key references session (session_id),
    ending     text not null,            -- closed | wrong-pin-limit | unreadable
    at         integer not null          -- unix ms
);

-- The User acknowledged the ending; it is never told again.
create table session_acknowledged (
    session_id text primary key references session (session_id),
    at         integer not null          -- unix ms
);


-- Rules 24, 25 and 37. The credential of a person as a series of events, one row per change:
-- the PIN set, a wrong entry counted, the lock reached, a right entry clearing the count. The
-- row carries the credential as it stands after the event, so a load reads one row and no
-- history has to be replayed. The PIN itself is never here: only its PBKDF2 derivation and the
-- salt of that derivation.
create table credential_event (
    id            integer primary key,
    user_id       text not null,
    event         text not null,     -- pin-set | wrong | locked | right
    pin_salt      blob null,         -- null: a credential without a PIN
    pin_hash      blob null,
    wrong_count   integer not null,
    locked_until  integer null,      -- unix ms; a delay, not a state
    at            integer not null,
    check ((pin_salt is null) = (pin_hash is null))
);
create index ix_credential_user on credential_event (user_id, id);

-- Rule 27. The six-digit code mailed when a launch suspends into enrolment: never the code,
-- only the mac of it. One live code per person; the newest unspent row within its lifetime.
create table confirmation_code (
    id            integer primary key,
    user_id       text not null,
    mail_address  text not null,
    code_mac      blob not null,
    expiry        integer not null,
    at            integer not null
);
create index ix_code_user on confirmation_code (user_id, id);

-- A wrong code, one row each: the tries of a code are counted, and the third voids it.
create table code_try (
    id      integer primary key,
    code_id integer not null references confirmation_code (id),
    at      integer not null
);
create index ix_code_try on code_try (code_id);

-- The code is spent: the PIN was set, the tries ran out, or the last attempt bound to it was
-- dropped. A spent code is never the live one again.
create table code_spent (
    code_id integer primary key references confirmation_code (id),
    at      integer not null
);

-- UC-2. A launch suspended at the PIN question: what the open needs once the PIN is set, and
-- the key of the browser that made the attempt, so the Session opens on that browser's key.
-- No lifetime of its own: it lives as long as the code it is bound to.
create table enrolment (
    attempt      text primary key,
    user_id      text not null,
    login        text not null,
    display_name text not null,
    patient_id   text not null,
    public_key   text not null,
    at           integer not null
);
create index ix_enrolment_user on enrolment (user_id);

-- The attempt was abandoned, or the PIN was set and every attempt of that person dropped with
-- it. A dropped attempt is never found again.
create table enrolment_dropped (
    attempt text primary key references enrolment (attempt),
    at      integer not null
);


-- What a Session has in flight: the data notice it was told, the signing challenge it holds,
-- and the answer a Submission was given. All three live minutes and are dropped whole, never
-- kept as unreadable entries. Nothing drops them yet: a lifetime is read at load, so a row past
-- it is already absent to every request, but it stays on disk until the sweep of #516 exists.
-- The sweep is a statement of its own, never part of a request's transaction.

-- Rule 44. The notice that the patient data could not be verified, one per Session, for two
-- minutes. The reading is the patient as the platform gave it, stored as its Dto under a
-- structure version; a release that cannot read it ends the Session, as an opened-with does.
-- The EHR data the notice was told over is stored as read, as the opened-with row holds it.
create table data_notice (
    id               integer primary key,
    session_id       text not null references session (session_id),
    nonce            text not null,
    json_version     integer null,       -- null: the platform had no reading to show
    data             text null,          -- json: Patient.Dto
    expiry           integer not null,
    at               integer not null,
    ehr_json_version integer null,
    ehr_data         text null,
    check ((data is null) = (json_version is null)),
    check ((ehr_json_version is null) = (ehr_data is null))
);
create index ix_data_notice on data_notice (session_id, id);

-- Rules 42 and 43. The challenge a signature answers: the digest of the order plan it was
-- issued over, never the plan itself, and the EHR data as read at that moment, which decides
-- whether the version is signed as verified.
create table challenge (
    id               integer primary key,
    session_id       text not null references session (session_id),
    nonce            text not null,
    digest           text not null,
    expiry           integer not null,
    at               integer not null,
    ehr_json_version integer null,
    ehr_data         text null,
    check ((ehr_json_version is null) = (ehr_data is null))
);
create index ix_challenge on challenge (session_id, id);

-- The challenge is spent: a commit used it, or a version was opened under it. A spent
-- challenge is never the live one again.
create table challenge_spent (
    challenge_id integer primary key references challenge (id),
    at           integer not null
);

-- Rule 45. What a Submission was answered, by Session and by the client's key, so that the
-- same Submission sent twice is answered once and the same way. The version and the head that
-- blocked are named by id: both are order_plan rows the answer can be rebuilt from.
create table submission_answer (
    session_id    text not null references session (session_id),
    idem_key      text not null,
    answer        text not null,     -- submitted | refused:<word>
    version_id    text null,         -- submitted: the version signed; blocked: the head
    opened_token  text null,         -- submitted: the token minted with it
    attempts_left integer null,      -- pin-wrong: the tries that remain
    locked_until  integer null,      -- locked: until when
    at            integer not null,
    primary key (session_id, idem_key)
);


-- What was done, by whom and to which Session, written in the same transaction as the act it
-- describes, so that an entry cannot exist for an act that did not land, nor an act land
-- without its entry. Never dropped: an audit entry outlives what it describes.
create table audit_entry (
    id         integer primary key,
    at         integer not null,        -- unix ms
    session_id text null,               -- null before a Session exists, as at a launch
    actor      text null,               -- the user id; null when the act had no known User
    action     text not null,           -- launched | opened | refused | signed | pin-set | ...
    outcome    text not null,           -- ok | refused
    detail     text null                -- what the action needs beside its name, as json
);
create index ix_audit_session on audit_entry (session_id, id);
create index ix_audit_at on audit_entry (at);


-- The sends of pharmacy documents that the pharmacy accepted: a row for each send of a document
-- set of a version.
create table pharmacy_send (
    id                   integer primary key,
    version_id           text not null references order_plan (version_id),
    document_set         text not null check (document_set in ('nicu', 'picu')),
    sent_by_user_id      text not null,
    sent_by_display_name text not null,
    sent_at              integer not null  -- unix ms
);
create index ix_pharmacy_send_version on pharmacy_send (version_id, id);


-- The append-only rule, held by the database.

create trigger order_plan_no_update before update on order_plan
begin select raise(abort, 'order_plan is append-only: UPDATE refused'); end;
create trigger order_plan_no_delete before delete on order_plan
begin select raise(abort, 'order_plan is append-only: DELETE refused'); end;

create trigger session_no_update before update on session
begin select raise(abort, 'session is append-only: UPDATE refused'); end;
create trigger session_no_delete before delete on session
begin select raise(abort, 'session is append-only: DELETE refused'); end;

create trigger session_opened_with_no_update before update on session_opened_with
begin select raise(abort, 'session_opened_with is append-only: UPDATE refused'); end;
create trigger session_opened_with_no_delete before delete on session_opened_with
begin select raise(abort, 'session_opened_with is append-only: DELETE refused'); end;

create trigger session_seen_no_update before update on session_seen
begin select raise(abort, 'session_seen is append-only: UPDATE refused'); end;
create trigger session_seen_no_delete before delete on session_seen
begin select raise(abort, 'session_seen is append-only: DELETE refused'); end;

create trigger session_ending_no_update before update on session_ending
begin select raise(abort, 'session_ending is append-only: UPDATE refused'); end;
create trigger session_ending_no_delete before delete on session_ending
begin select raise(abort, 'session_ending is append-only: DELETE refused'); end;

create trigger session_acknowledged_no_update before update on session_acknowledged
begin select raise(abort, 'session_acknowledged is append-only: UPDATE refused'); end;
create trigger session_acknowledged_no_delete before delete on session_acknowledged
begin select raise(abort, 'session_acknowledged is append-only: DELETE refused'); end;

create trigger credential_event_no_update before update on credential_event
begin select raise(abort, 'credential_event is append-only: UPDATE refused'); end;
create trigger credential_event_no_delete before delete on credential_event
begin select raise(abort, 'credential_event is append-only: DELETE refused'); end;

create trigger confirmation_code_no_update before update on confirmation_code
begin select raise(abort, 'confirmation_code is append-only: UPDATE refused'); end;
create trigger confirmation_code_no_delete before delete on confirmation_code
begin select raise(abort, 'confirmation_code is append-only: DELETE refused'); end;

create trigger code_try_no_update before update on code_try
begin select raise(abort, 'code_try is append-only: UPDATE refused'); end;
create trigger code_try_no_delete before delete on code_try
begin select raise(abort, 'code_try is append-only: DELETE refused'); end;

create trigger code_spent_no_update before update on code_spent
begin select raise(abort, 'code_spent is append-only: UPDATE refused'); end;
create trigger code_spent_no_delete before delete on code_spent
begin select raise(abort, 'code_spent is append-only: DELETE refused'); end;

create trigger enrolment_no_update before update on enrolment
begin select raise(abort, 'enrolment is append-only: UPDATE refused'); end;
create trigger enrolment_no_delete before delete on enrolment
begin select raise(abort, 'enrolment is append-only: DELETE refused'); end;

create trigger enrolment_dropped_no_update before update on enrolment_dropped
begin select raise(abort, 'enrolment_dropped is append-only: UPDATE refused'); end;
create trigger enrolment_dropped_no_delete before delete on enrolment_dropped
begin select raise(abort, 'enrolment_dropped is append-only: DELETE refused'); end;

create trigger audit_entry_no_update before update on audit_entry
begin select raise(abort, 'audit_entry is append-only: UPDATE refused'); end;
create trigger audit_entry_no_delete before delete on audit_entry
begin select raise(abort, 'audit_entry is append-only: DELETE refused'); end;

create trigger pharmacy_send_no_update before update on pharmacy_send
begin select raise(abort, 'pharmacy_send is append-only: UPDATE refused'); end;
create trigger pharmacy_send_no_delete before delete on pharmacy_send
begin select raise(abort, 'pharmacy_send is append-only: DELETE refused'); end;

create trigger launch_record_no_update before update on launch_record
begin select raise(abort, 'launch_record is append-only: UPDATE refused'); end;

create trigger launch_outcome_no_update before update on launch_outcome
begin select raise(abort, 'launch_outcome is append-only: UPDATE refused'); end;

create trigger data_notice_no_update before update on data_notice
begin select raise(abort, 'data_notice is append-only: UPDATE refused'); end;

create trigger challenge_no_update before update on challenge
begin select raise(abort, 'challenge is append-only: UPDATE refused'); end;

create trigger challenge_spent_no_update before update on challenge_spent
begin select raise(abort, 'challenge_spent is append-only: UPDATE refused'); end;

create trigger submission_answer_no_update before update on submission_answer
begin select raise(abort, 'submission_answer is append-only: UPDATE refused'); end;
